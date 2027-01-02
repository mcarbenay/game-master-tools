import { BufferAttribute, BufferGeometry, CanvasTexture, SRGBColorSpace } from 'three';
import { DOTS } from './dots';
import type { DieLook } from './kits';
import { shapeOf, textOf, valueOfRank, type Shape } from './shapes';

/** Part of each face that the rounded edges take. */
const BEVEL = 0.1;
const CELL_PIXELS = 256;
const NUMBER_FONT = 'Cinzel';

/** Room in a cell around the face, so that colors do not leak. */
const MARGIN = 1.06;

const geometries = new Map<number, BufferGeometry>();

/** The numbers are drawn with the letters of the names. To wait for before the first die. */
export const loadFont = () => document.fonts.load(`700 64px ${NUMBER_FONT}`, '0123456789').catch(() => []);

/** The die with softened edges: each face shrinks, and bands join them. */
export function geometryOf(sides: number): BufferGeometry {
  const shape = shapeOf(sides);
  const key = sides === 100 ? 10 : sides;
  const known = geometries.get(key);
  if (known) return known;

  const points: number[] = [];
  const normals: number[] = [];
  const uvs: number[] = [];
  const { across, size } = sheetOf(shape);
  /** A corner of a face, drawn a little inside. */
  type Spot = [face: number, corner: number];
  const inset = ([face, corner]: Spot) => shape.corners[shape.faces[face].corners[corner]].clone().lerp(shape.faces[face].center, BEVEL);
  const triangle = (spots: Spot[], numbered: boolean) => {
    const [a, b, c] = spots.map(inset);
    if (b.clone().sub(a).cross(c.clone().sub(a)).dot(a) < 0) spots.reverse();
    for (const spot of spots) {
      const { normal, center, up } = shape.faces[spot[0]];
      const point = inset(spot);
      points.push(...point.toArray());
      normals.push(...normal.toArray());
      // The corner of the sheet has the color of the body.
      let [u, v] = [0.01, 0.01];
      if (numbered) {
        const from = point.sub(center);
        u = (spot[0] % across) + 0.5 + from.dot(up.clone().cross(normal)) / (2 * size);
        v = Math.floor(spot[0] / across) + 0.5 - from.dot(up) / (2 * size);
      }
      uvs.push(u / across, 1 - v / across);
    }
  };

  const edges = new Map<string, Spot[]>();
  const tips = shape.corners.map(() => [] as Spot[]);
  shape.faces.forEach(({ corners }, face) => {
    corners.forEach((rank, corner) => {
      const next = (corner + 1) % corners.length;
      if (corner > 1) triangle([[face, 0], [face, corner - 1], [face, corner]], true);
      tips[rank].push([face, corner]);
      const edge = [rank, corners[next]].sort((a, b) => a - b).join();
      edges.set(edge, [...(edges.get(edge) ?? []), [face, corner], [face, next]]);
    });
  });
  for (const [a, b, c, d] of edges.values()) {
    triangle([a, b, c], false);
    triangle([a, c, d], false);
  }
  tips.forEach((tip, rank) => {
    const out = shape.corners[rank].clone().normalize();
    const side = shape.faces[tip[0][0]].normal.clone().cross(out).normalize();
    const other = out.clone().cross(side);
    const angle = ([face]: Spot) => Math.atan2(shape.faces[face].normal.dot(other), shape.faces[face].normal.dot(side));
    tip.sort((a, b) => angle(a) - angle(b));
    for (let index = 2; index < tip.length; index++) triangle([tip[0], tip[index - 1], tip[index]], false);
  });

  const geometry = new BufferGeometry();
  geometry.setAttribute('position', new BufferAttribute(new Float32Array(points), 3));
  geometry.setAttribute('normal', new BufferAttribute(new Float32Array(normals), 3));
  geometry.setAttribute('uv', new BufferAttribute(new Float32Array(uvs), 2));
  geometries.set(key, geometry);
  return geometry;
}

/** All the faces on one sheet, one cell each. */
export function textureOf(sides: number, look: DieLook): CanvasTexture {
  const shape = shapeOf(sides);
  const { across, size } = sheetOf(shape);
  const canvas = document.createElement('canvas');
  canvas.width = canvas.height = across * CELL_PIXELS;
  const pen = canvas.getContext('2d')!;
  pen.fillStyle = look.body;
  pen.fillRect(0, 0, canvas.width, canvas.height);
  pen.fillStyle = pen.strokeStyle = look.ink;
  pen.textAlign = 'center';
  const scale = CELL_PIXELS / (2 * size);

  shape.faces.forEach(({ corners, center, normal, up }, face) => {
    const right = up.clone().cross(normal);
    const flat = corners.map((corner) => {
      const from = shape.corners[corner].clone().sub(center);
      return { x: from.dot(right) * scale, y: -from.dot(up) * scale };
    });
    const inside = Math.min(...flat.map((one, index) => distanceToSide(one, flat[(index + 1) % flat.length])));
    pen.save();
    pen.translate(((face % across) + 0.5) * CELL_PIXELS, (Math.floor(face / across) + 0.5) * CELL_PIXELS);
    pen.globalAlpha = 0.55;
    pen.lineWidth = CELL_PIXELS * 0.012;
    pen.beginPath();
    flat.forEach(({ x, y }) => pen.lineTo(x * 0.84, y * 0.84));
    pen.closePath();
    pen.stroke();
    pen.globalAlpha = 1;
    if (shape.pyramid) {
      // The corner on top is read, so each corner has its number: that of the face across from it.
      corners.forEach((corner, index) => {
        const { x, y } = flat[index];
        const across = shape.faces.findIndex((one) => !one.corners.includes(corner));
        pen.save();
        pen.rotate(Math.atan2(x, -y));
        pen.translate(0, -Math.hypot(x, y) * 0.48);
        write(pen, textOf(sides, shape.values[across]), inside * 0.85, false);
        pen.restore();
      });
    } else if (sides === 6 && look.dots) {
      drawDots(pen, shape.values[face], inside);
    } else {
      const text = textOf(sides, valueOfRank(sides, shape.values[face]));
      const numbers = shape.faces.length > 8 || sides === 100;
      // A triangle leaves room on the sides of its circle.
      const room = corners.length === 3 ? 1.25 : 1;
      write(pen, text, inside * room * (text.length > 1 ? 1.02 : 1.3), numbers && /^[69]$/.test(text));
    }
    pen.restore();
  });

  const texture = new CanvasTexture(canvas);
  texture.colorSpace = SRGBColorSpace;
  texture.anisotropy = 4;
  return texture;
}

/** @param half Of the side of the face. */
function drawDots(pen: CanvasRenderingContext2D, value: number, half: number) {
  for (const [x, y] of DOTS[value]) {
    pen.beginPath();
    pen.arc(x * half * 0.46, y * half * 0.46, half * 0.15, 0, Math.PI * 2);
    pen.fill();
  }
}

/** Centered on what is drawn rather than on the line of text. */
function write(pen: CanvasRenderingContext2D, text: string, height: number, underlined: boolean) {
  pen.font = `700 ${height}px ${NUMBER_FONT}, serif`;
  const { actualBoundingBoxAscent: above, actualBoundingBoxDescent: below, width } = pen.measureText(text);
  const line = (above - below) / 2;
  pen.fillText(text, 0, line);
  // Tells a 6 from a 9.
  if (underlined) pen.fillRect(-width * 0.38, line + height * 0.1, width * 0.76, height * 0.07);
}

function sheetOf(shape: Shape) {
  const across = Math.ceil(Math.sqrt(shape.faces.length));
  const reach = Math.max(...shape.faces.flatMap(({ corners, center }) => corners.map((corner) => shape.corners[corner].distanceTo(center))));
  return { across, size: reach * MARGIN };
}

function distanceToSide(a: { x: number; y: number }, b: { x: number; y: number }) {
  return Math.abs(a.x * b.y - a.y * b.x) / Math.hypot(b.x - a.x, b.y - a.y);
}
