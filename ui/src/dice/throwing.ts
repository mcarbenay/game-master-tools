import RAPIER from '@dimforge/rapier3d-compat';
import { Quaternion, Vector3 } from 'three';
import type { ThrownDie } from '../characters/types';
import { faceRead, rankOf, readable, shapeOf, swapFaces } from './shapes';

export const FRAMES_PER_SECOND = 60;

/** Lengths are in halves of a die. This falls slower than real dice, for a screen seen from afar. */
const GRAVITY = -70;
const MAX_WAVE_FRAMES = 130;
const MAX_LAST_FRAMES = 240;
/** Room that a die takes once in line. */
const CELL = 2.75;
/** Few dice do not fill the place: they need some to roll. */
const MIN_ACROSS = 1.8;

export interface Floor {
  width: number;
  depth: number;
}

export interface Path {
  /** When the die appears. */
  start: number;
  /** Seven numbers for each frame from the start: a place and a turn. */
  frames: Float32Array;
  /** Where it goes to be read. */
  place: Vector3;
  turn: Quaternion;
}

export interface Throw {
  paths: Path[];
  /** How many frames until everything lies still. */
  length: number;
  floor: Floor;
}

export const ready = () => RAPIER.init();

/** As many dice in a row as it takes to see them large, in a place of these proportions. */
export function floorFor(count: number, ratio: number): Floor {
  let best: Floor | null = null;
  for (let across = 1; across <= count; across++) {
    const width = Math.max(across, MIN_ACROSS) * CELL;
    const depth = Math.max(Math.ceil(count / across), MIN_ACROSS) * CELL;
    const floor = { width: Math.max(width, depth * ratio), depth: Math.max(depth, width / ratio) };
    if (!best || floor.width < best.width - 0.01) best = floor;
  }
  return best!;
}

/**
 * Rolls the dice ahead of time, with the laws of physics, then turns each one in its own outline so that it
 * falls on the face that is already known. The same seed gives the same throw on every screen.
 */
export function rollDice(dice: ThrownDie[], floor: Floor, seed: string): Throw {
  const random = randomFrom(seed);
  const world = new RAPIER.World({ x: 0, y: GRAVITY, z: 0 });
  world.timestep = 1 / FRAMES_PER_SECOND;
  const back = raiseWalls(world, floor, dice.length);

  const waves = [...new Set(dice.map((die) => die.wave))].sort((a, b) => a - b);
  const rolling: { body: RAPIER.RigidBody; rank: number; start: number; track: number[] }[] = [];
  let frame = 0;
  for (const wave of waves) {
    const ranks = dice.flatMap((die, rank) => (die.wave === wave ? [rank] : []));
    ranks.forEach((rank, index) => rolling.push({ body: launch(world, dice[rank].sides, index, ranks.length, floor, back, random), rank, start: frame, track: [] }));
    const last = frame + (wave === waves[waves.length - 1] ? MAX_LAST_FRAMES : MAX_WAVE_FRAMES);
    for (let still = 0; frame < last && still < 8; frame++) {
      world.step();
      let moving = false;
      for (const { body, track } of rolling) {
        const { x, y, z } = body.translation();
        const turn = body.rotation();
        track.push(x, y, z, turn.x, turn.y, turn.z, turn.w);
        moving ||= length(body.linvel()) > 0.25 || length(body.angvel()) > 0.25;
      }
      still = moving ? 0 : still + 1;
    }
  }
  world.free();

  const places = inLine(dice, floor);
  const paths: Path[] = [];
  for (const { rank, start, track } of rolling) {
    const { sides, face } = dice[rank];
    const shape = shapeOf(sides);
    const wanted = shape.values.indexOf(rankOf(sides, face));
    const end = new Quaternion().fromArray(track, track.length - 4);
    const swap = swapFaces(shape, wanted, faceRead(shape, end));
    const frames = new Float32Array(track);
    const turn = new Quaternion();
    for (let at = 3; at < frames.length; at += 7) turn.fromArray(frames, at).multiply(swap).toArray(frames, at);
    paths[rank] = { start, frames, place: places[rank], turn: readable(shape, wanted) };
  }
  return { paths, length: frame, floor };
}

/** Invisible. Answers where the one behind the dice is. */
function raiseWalls(world: RAPIER.World, { width, depth }: Floor, count: number) {
  const back = -depth / 2 - 8 - Math.ceil(count / 4);
  const middle = (depth / 2 + back) / 2;
  const half = (depth / 2 - back) / 2;
  const wall = (x: number, y: number, z: number, w: number, h: number, d: number) =>
    world.createCollider(RAPIER.ColliderDesc.cuboid(w, h, d).setTranslation(x, y, z).setFriction(0.6).setRestitution(0.35));
  wall(0, -1, middle, width / 2 + 2, 1, half + 2);
  wall(-width / 2 - 1, 30, middle, 1, 30, half + 2);
  wall(width / 2 + 1, 30, middle, 1, 30, half + 2);
  wall(0, 30, depth / 2 + 1, width / 2 + 2, 30, 1);
  wall(0, 30, back - 1, width / 2 + 2, 30, 1);
  return back;
}

/** A handful from behind, above the edge of the screen. */
function launch(world: RAPIER.World, sides: number, index: number, count: number, floor: Floor, back: number, random: () => number) {
  const across = Math.max(1, Math.min(count, Math.floor(floor.width / 2.8)));
  const row = Math.floor(index / across);
  const inRow = Math.min(across, count - row * across);
  const x = ((index % across) - (inRow - 1) / 2) * 2.7 + (random() - 0.5) * (count === 1 ? floor.width / 3 : 0.1);
  const deep = Math.max(1, Math.floor((-floor.depth / 2 - back - 2) / 2.8));
  const z = -floor.depth / 2 - 2 - (row % deep) * 2.7;
  const y = 3.5 + Math.floor(row / deep) * 2.8 + random();
  const turn = new Quaternion().setFromAxisAngle(new Vector3(random() - 0.5, random() - 0.5, random() - 0.5).normalize(), random() * Math.PI * 2);
  const spin = () => (random() - 0.5) * 24;
  const body = world.createRigidBody(
    RAPIER.RigidBodyDesc.dynamic()
      .setTranslation(x, y, z)
      .setRotation(turn)
      // Far enough to cross the floor, whatever its depth.
      .setLinvel((random() - 0.5) * 8 - x, 2, 9 + floor.depth * 1.3 + random() * 6)
      .setAngvel({ x: 10 + random() * 14, y: spin(), z: spin() })
      .setAngularDamping(0.3)
      .setCcdEnabled(true),
  );
  const points = new Float32Array(shapeOf(sides).corners.flatMap((one) => one.toArray()));
  world.createCollider(RAPIER.ColliderDesc.convexHull(points)!.setFriction(0.6).setRestitution(0.35).setDensity(1), body);
  return body;
}

/** In rows, those that count first. */
function inLine(dice: ThrownDie[], floor: Floor): Vector3[] {
  const order = dice.map((_, rank) => rank);
  const first = { good: 0, neutral: 1, bad: 2, disaster: 2 };
  if (dice.length > 4) order.sort((a, b) => first[dice[a].tone] - first[dice[b].tone] || dice[b].face - dice[a].face || a - b);
  const across = Math.max(1, Math.min(dice.length, Math.floor(floor.width / CELL + 0.01)));
  const rows = Math.ceil(dice.length / across);
  const places: Vector3[] = [];
  order.forEach((rank, index) => {
    const row = Math.floor(index / across);
    const inRow = Math.min(across, dice.length - row * across);
    const x = ((index % across) - (inRow - 1) / 2) * CELL;
    places[rank] = new Vector3(x, shapeOf(dice[rank].sides).height, (row - (rows - 1) / 2) * CELL);
  });
  return places;
}

const length = ({ x, y, z }: { x: number; y: number; z: number }) => Math.hypot(x, y, z);

function randomFrom(text: string) {
  let state = 0;
  for (const letter of text) state = (Math.imul(state, 31) + letter.charCodeAt(0)) | 0;
  return () => {
    state = (state + 0x6d2b79f5) | 0;
    let mixed = Math.imul(state ^ (state >>> 15), 1 | state);
    mixed = (mixed + Math.imul(mixed ^ (mixed >>> 7), 61 | mixed)) ^ mixed;
    return ((mixed ^ (mixed >>> 14)) >>> 0) / 4294967296;
  };
}
