import { expect, test } from 'vitest';
import type { MapRoom } from './api';
import { areaBetween, cellAt, pointOf, roomAt, rowsFor, shortName } from './mapGrid';

const grid = { columns: 16, rows: 10 };

test('finds the cell under a point, even just outside the map', () => {
  expect(cellAt({ x: 0.5, y: 0.55 }, grid)).toEqual({ column: 8, row: 5 });
  expect(cellAt({ x: 1.2, y: -0.1 }, grid)).toEqual({ column: 15, row: 0 });
});

test.each([12, 16, 21, 30, 49])('finds each cell again from its own corner, with %i columns', (columns) => {
  for (let column = 0; column < columns; column++) {
    const own = { columns, rows: 10 };
    const { x, y } = pointOf({ column, row: 3 }, own);
    expect(cellAt({ x: x + 0.5 / columns, y: y + 0.05 }, own)).toEqual({ column, row: 3 });
  }
});

test('draws the same room whichever corner comes first', () => {
  const expected = { x: 2 / 16, y: 0.1, width: 4 / 16, height: 0.3 };
  expect(areaBetween({ column: 2, row: 1 }, { column: 5, row: 3 }, grid)).toEqual(expected);
  expect(areaBetween({ column: 5, row: 1 }, { column: 2, row: 3 }, grid)).toEqual(expected);
});

test('chooses the room on top', () => {
  const room = (id: string, x: number, width: number): MapRoom => ({ id, name: id, x, y: 0, width, height: 1, visible: false });
  const rooms = [room('below', 0, 1), room('above', 0.5, 0.2)];
  expect(roomAt(rooms, { x: 0.6, y: 0.5 })?.id).toBe('above');
  expect(roomAt(rooms, { x: 0.8, y: 0.5 })?.id).toBe('below');
});

test.each([
  [16, 1.6, 10],
  [20, 0.5, 40],
  [1, 9, 1],
])('gives square cells: %i columns, ratio %f', (columns, ratio, rows) => {
  expect(rowsFor(columns, ratio)).toBe(rows);
});

test.each([
  ['Le curé Anselme', 'cu'],
  ['L’esprit', 'es'],
  ['Goule 2', 'G2'],
  ['Goule 12', 'G12'],
  ['Lena', 'Le'],
  ['Le', 'Le'],
])('shortens %s to %s', (name, expected) => {
  expect(shortName(name)).toBe(expected);
});
