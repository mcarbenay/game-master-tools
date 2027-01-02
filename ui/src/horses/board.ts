import { AROUND, HOME, STABLE } from './types';

export type Point = [x: number, y: number];

const run = (count: number, [x, y]: Point, [dx, dy]: Point): Point[] => Array.from({ length: count }, (_, index) => [x + dx * index, y + dy * index]);

/** The first quarter of the way around, on a board of 15 by 15: along the arm on the left, then up. */
const quarter: Point[] = [...run(7, [0, 6], [1, 0]), ...run(6, [6, 5], [0, -1]), [7, 0]];

/** A quarter of a turn around the centre, as many times as the number of the corner. */
export const turned = ([x, y]: Point, corner: number): Point => (corner === 0 ? [x, y] : turned([14 - y, x], corner - 1));

export const ring: Point[] = [0, 1, 2, 3].flatMap((corner) => quarter.map((point) => turned(point, corner)));
export const ladder = (corner: number) => run(6, [1, 7], [1, 0]).map((point) => turned(point, corner));
export const stable = (corner: number) => turned([2.5, 2.5], corner);

/** @param rank Of the horse among those of its player, for the places that hold several. */
export function pointOf(place: number, corner: number, rank: number): Point {
  // Once home, a horse is back in its stable, for good.
  if (place === STABLE || place === HOME) return turned([1.7 + (rank % 2) * 1.6, 1.7 + Math.floor(rank / 2) * 1.6], corner);
  return place >= AROUND ? ladder(corner)[place - AROUND] : ring[(place + corner * 14) % AROUND];
}
