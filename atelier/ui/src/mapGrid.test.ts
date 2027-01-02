import { expect, test } from 'vitest';
import type { MapItem, MapRoom } from './api';
import { areaBetween, cellAt, cornerAround, itemAt, pointOf, roomAt, rowsFor, shortName, trimmed, turned } from './mapGrid';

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

test('turns a shape clockwise, back to itself after four quarters', () => {
  expect(turned(['##', '#.'], 1)).toEqual(['##', '.#']);
  expect(turned(['###'], 1)).toEqual(['#', '#', '#']);
  expect(turned(['##', '#.'], 4)).toEqual(['##', '#.']);
});

test('lays an item around a cell without leaving the map', () => {
  expect(cornerAround({ column: 5, row: 5 }, ['###'], grid)).toEqual(pointOf({ column: 4, row: 5 }, grid));
  expect(cornerAround({ column: 15, row: 9 }, ['##', '##'], grid)).toEqual(pointOf({ column: 14, row: 8 }, grid));
});

test('finds the item above the others, by the cells it takes', () => {
  const items = [{ id: 'corner', shape: ['##', '#.'] }] as MapItem[];
  const laid = (id: string, column: number) => ({ id, itemId: 'corner', ...pointOf({ column, row: 2 }, grid), turns: 0, hidden: false });
  const at = (column: number, row: number) =>
    itemAt([laid('a', 2), laid('b', 3)], items, pointOf({ column: column + 0.5, row: row + 0.5 }, grid), grid)?.id;
  expect([at(2, 2), at(3, 2), at(3, 3), at(4, 3)]).toEqual(['a', 'b', 'b', undefined]);
});

test('removes the empty borders of a shape', () => {
  expect(trimmed(['....', '.#..', '....', '.##.'])).toEqual(['#.', '..', '##']);
  expect(trimmed(['..'])).toBeNull();
});
