import { Matrix4, Quaternion, Vector3 } from 'three';

/** One side of a die. */
export interface Face {
  /** Ranks of its corners, counterclockwise seen from outside. */
  corners: number[];
  center: Vector3;
  normal: Vector3;
  /** Where the top of its number points. */
  up: Vector3;
}

/** A solid, without its numbers. */
export interface Shape {
  corners: Vector3[];
  faces: Face[];
  /** For each face, the one that reads when it is on top. */
  values: number[];
  /** A pyramid lands on a face: the corner on top is read, and written on each face around it. */
  pyramid: boolean;
  /** From the center to a face: how high a resting die is. */
  height: number;
}

const GOLDEN = (1 + Math.sqrt(5)) / 2;

/** Corners, and their distance to the center. Real dice of a set are about as large as one another. */
const solids: Record<number, { corners: number[][]; radius: number }> = {
  4: { corners: [[1, 1, 1], [1, -1, -1], [-1, 1, -1], [-1, -1, 1]], radius: 1.35 },
  6: { corners: signs([1, 1, 1]), radius: 1.3 },
  8: { corners: [...signs([1, 0, 0]), ...signs([0, 1, 0]), ...signs([0, 0, 1])], radius: 1.25 },
  10: { corners: kites(), radius: 1.25 },
  12: { corners: [...signs([1, 1, 1]), ...turns([0, 1 / GOLDEN, GOLDEN])], radius: 1.2 },
  20: { corners: turns([0, 1, GOLDEN]), radius: 1.25 },
};

const shapes = new Map<number, Shape>();

export function shapeOf(sides: number): Shape {
  const key = sides === 100 ? 10 : sides;
  let shape = shapes.get(key);
  if (!shape) shapes.set(key, (shape = build(key)));
  return shape;
}

/** What is written for this value. */
export function textOf(sides: number, value: number) {
  if (sides === 100) return String(value).padStart(2, '0');
  return String(sides === 10 ? value % 10 : value);
}

/** The value of the face in the numbering of the shape, which starts at 1. */
export const rankOf = (sides: number, value: number) => (sides === 100 ? value / 10 || 10 : value);

export const valueOfRank = (sides: number, rank: number) => (sides === 100 ? (rank % 10) * 10 : rank);

/** The turn that lays this face in the place of the other one, without changing the outline of the die. */
export function swapFaces(shape: Shape, from: number, to: number): Quaternion {
  const origin = frame(shape.faces[from].normal, towards(shape, from, 0)).invert();
  for (let corner = 0; corner < shape.faces[to].corners.length; corner++) {
    const turn = frame(shape.faces[to].normal, towards(shape, to, corner)).multiply(origin);
    const fits = shape.corners.every((one) => {
      const turned = one.clone().applyMatrix4(turn);
      return shape.corners.some((other) => other.distanceTo(turned) < 1e-3);
    });
    if (fits) return new Quaternion().setFromRotationMatrix(turn);
  }
  throw new Error('These faces differ');
}

/** The turn that shows this face to someone looking from above, its number upright. */
export function readable(shape: Shape, face: number): Quaternion {
  const { normal, up } = shape.faces[face];
  const away = new Vector3(0, 0, -1);
  if (!shape.pyramid) return new Quaternion().setFromRotationMatrix(frame(new Vector3(0, 1, 0), away).multiply(frame(normal, up).invert()));
  // The face lies on the table, and the one that holds the first corner of it comes forward.
  const front = shape.faces[shape.faces.findIndex((_, index) => index !== face)].normal;
  const flat = front.clone().addScaledVector(normal, -front.dot(normal)).normalize();
  return new Quaternion().setFromRotationMatrix(frame(new Vector3(0, -1, 0), away.negate()).multiply(frame(normal, flat).invert()));
}

/** Rank of the face that is read in this position. */
export function faceRead(shape: Shape, position: Quaternion): number {
  const up = new Vector3(0, shape.pyramid ? -1 : 1, 0).applyQuaternion(position.clone().invert());
  return shape.faces.reduce((best, face, index) => (face.normal.dot(up) > shape.faces[best].normal.dot(up) ? index : best), 0);
}

function build(sides: number): Shape {
  const { corners: raw, radius } = solids[sides];
  // All the corners of a ten-sided die are not as far from its center.
  const scale = radius / Math.max(...raw.map((one) => Math.hypot(...one)));
  const corners = raw.map(([x, y, z]) => new Vector3(x, y, z).multiplyScalar(scale));
  const faces = facesOf(corners).map((ranks): Face => {
    const center = ranks.reduce((sum, rank) => sum.add(corners[rank]), new Vector3()).divideScalar(ranks.length);
    const normal = normalOf(corners, ranks);
    // Square to a side on a cube, and elsewhere towards the corner farthest from the center, as on real dice.
    const far = ranks.reduce((best, rank) => (corners[rank].distanceTo(center) > corners[best].distanceTo(center) + 1e-6 ? rank : best));
    const target = sides === 6 ? corners[ranks[0]].clone().add(corners[ranks[1]]).divideScalar(2) : corners[far].clone();
    // The number of a ten-sided die has its foot towards the pole.
    const up = target.sub(center).normalize().multiplyScalar(sides === 10 ? -1 : 1);
    return { corners: ranks, center, normal, up };
  });
  return { corners, faces, values: valuesOf(faces, sides), pyramid: sides === 4, height: faces[0].normal.dot(faces[0].center) };
}

/** Opposite faces always add up to the same number, and neighbours do not follow one another. */
function valuesOf(faces: Face[], sides: number): number[] {
  if (sides === 4) return [1, 2, 3, 4];
  const values = faces.map(() => 0);
  // A ten-sided die goes from 0 to 9. Here its zero is a ten.
  const first = sides === 10 ? [7, 1, 9, 3, 5] : faces.map((_, index) => (index % 2 ? sides - index : index + 1));
  const tops = sides === 10 ? aroundPole(faces) : faces.map((_, index) => index);
  for (const index of tops) {
    if (values[index]) continue;
    const value = first.shift()!;
    const opposite = faces.findIndex((face) => face.normal.dot(faces[index].normal) < -0.999);
    values[index] = value;
    values[opposite] = sides === 10 ? 9 - value || 10 : sides + 1 - value;
  }
  return values;
}

function aroundPole(faces: Face[]) {
  const angle = (face: Face) => Math.atan2(face.normal.y, face.normal.x);
  return faces.flatMap((face, index) => (face.normal.z > 0 ? [index] : [])).sort((a, b) => angle(faces[a]) - angle(faces[b]));
}

/** Every plane through three corners that leaves the others on one side. */
function facesOf(corners: Vector3[]): number[][] {
  const found = new Map<string, number[]>();
  for (let a = 0; a < corners.length; a++) {
    for (let b = a + 1; b < corners.length; b++) {
      for (let c = b + 1; c < corners.length; c++) {
        const normal = normalOf(corners, [a, b, c]);
        if (normal.dot(corners[a]) < 0) normal.negate();
        const distance = normal.dot(corners[a]);
        if (corners.some((one) => normal.dot(one) > distance + 1e-3)) continue;
        const ranks = corners.flatMap((one, rank) => (normal.dot(one) > distance - 1e-3 ? [rank] : []));
        found.set(ranks.join(), around(corners, ranks, normal));
      }
    }
  }
  return [...found.values()];
}

function around(corners: Vector3[], ranks: number[], normal: Vector3) {
  const center = ranks.reduce((sum, rank) => sum.add(corners[rank]), new Vector3()).divideScalar(ranks.length);
  const x = corners[ranks[0]].clone().sub(center).normalize();
  const y = normal.clone().cross(x);
  const angle = (rank: number) => {
    const from = corners[rank].clone().sub(center);
    return Math.atan2(from.dot(y), from.dot(x));
  };
  return [...ranks].sort((a, b) => angle(a) - angle(b));
}

function normalOf(corners: Vector3[], [a, b, c]: number[]) {
  return corners[b].clone().sub(corners[a]).cross(corners[c].clone().sub(corners[a])).normalize();
}

const towards = (shape: Shape, face: number, corner: number) =>
  shape.corners[shape.faces[face].corners[corner]].clone().sub(shape.faces[face].center).normalize();

/** The axes of a face: across, up, and out of it. */
function frame(normal: Vector3, up: Vector3) {
  return new Matrix4().makeBasis(up.clone().cross(normal), up, normal);
}

function signs([x, y, z]: number[]) {
  const both = (value: number) => (value ? [value, -value] : [0]);
  return both(x).flatMap((a) => both(y).flatMap((b) => both(z).map((c) => [a, b, c])));
}

function turns([x, y, z]: number[]) {
  return [...signs([x, y, z]), ...signs([z, x, y]), ...signs([y, z, x])];
}

/** Ten kites: a belt of ten corners that goes up and down just enough for each kite to be flat. */
function kites() {
  const wave = (1 - Math.cos(Math.PI / 5)) / (1 + Math.cos(Math.PI / 5));
  const belt = Array.from({ length: 10 }, (_, index) => {
    const angle = (index * Math.PI) / 5;
    return [Math.cos(angle), Math.sin(angle), index % 2 ? wave : -wave];
  });
  return [...belt, [0, 0, 1], [0, 0, -1]];
}
