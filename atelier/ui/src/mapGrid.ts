import type { GameMap, MapItem, MapPoint, MapRoom, PlacedItem } from './api';

export interface Cell {
  column: number;
  row: number;
}

type Grid = Pick<GameMap, 'columns' | 'rows'>;
type Area = Pick<MapRoom, 'x' | 'y' | 'width' | 'height'>;

export const DEFAULT_RATIO = 16 / 10;
export const MAX_COLUMNS = 100;

/** The number of rows that makes the cells as square as possible. */
export const rowsFor = (columns: number, ratio: number) => Math.min(500, Math.max(1, Math.round(columns / ratio)));

const indexOf = (value: number, count: number) => Math.min(count - 1, Math.max(0, Math.floor(value * count)));

/** The cell under a point of the map. A point outside gives the nearest cell. */
export const cellAt = (point: MapPoint, grid: Grid): Cell => ({
  column: indexOf(point.x, grid.columns),
  row: indexOf(point.y, grid.rows),
});

export const pointOf = (cell: Cell, grid: Grid): MapPoint => ({ x: cell.column / grid.columns, y: cell.row / grid.rows });

/** The area that goes from one cell to another, both included. */
export function areaBetween(a: Cell, b: Cell, grid: Grid): Area {
  return {
    ...pointOf({ column: Math.min(a.column, b.column), row: Math.min(a.row, b.row) }, grid),
    width: (Math.abs(a.column - b.column) + 1) / grid.columns,
    height: (Math.abs(a.row - b.row) + 1) / grid.rows,
  };
}

/** The last room drawn is above the others. */
export const roomAt = (rooms: MapRoom[], { x, y }: MapPoint) =>
  rooms.findLast((room) => x >= room.x && x < room.x + room.width && y >= room.y && y < room.y + room.height);

/** The cells of an item, turned clockwise by quarters. */
export function turned(shape: string[], turns: number): string[] {
  let rows = shape;
  for (let turn = 0; turn < turns % 4; turn++)
    rows = [...rows[0]].map((_, column) => rows.map((row) => row[column]).reverse().join(''));
  return rows;
}

/** The corner that puts the middle of a shape in a cell, without leaving the map. */
export function cornerAround(cell: Cell, shape: string[], grid: Grid): MapPoint {
  const within = (index: number, length: number, count: number) =>
    Math.min(Math.max(0, count - length), Math.max(0, index - Math.floor(length / 2)));
  return pointOf(
    { column: within(cell.column, shape[0].length, grid.columns), row: within(cell.row, shape.length, grid.rows) },
    grid,
  );
}

/** The item above the others that takes the cell under a point. */
export const itemAt = (placed: PlacedItem[], items: MapItem[], point: MapPoint, grid: Grid) =>
  placed.findLast(({ itemId, turns, x, y }) => {
    const item = items.find((one) => one.id === itemId);
    if (!item) return false;
    const cell = cellAt(point, grid);
    const row = cell.row - Math.round(y * grid.rows);
    const column = cell.column - Math.round(x * grid.columns);
    return turned(item.shape, turns)[row]?.[column] === '#';
  });

/** Without its empty borders. Null when no cell is taken. */
export function trimmed(shape: string[]): string[] | null {
  const rows = shape.filter((_, index) => shape.slice(0, index + 1).some(hasCell) && shape.slice(index).some(hasCell));
  if (rows.length === 0) return null;
  const first = Math.min(...rows.filter(hasCell).map((row) => row.indexOf('#')));
  const last = Math.max(...rows.map((row) => row.lastIndexOf('#')));
  return rows.map((row) => row.slice(first, last + 1));
}
const hasCell = (row: string) => row.includes('#');

/** Unique inside its map. The browser's own generator does not work without HTTPS. */
export const newId = () => Math.random().toString(36).slice(2, 12);

/** What fits on a token: « cu » for « Le curé », « G2 » for « Goule 2 ». */
export function shortName(name: string) {
  const word = name.trim().replace(/^(le|la|les|un|une|des)\s+|^l['’]/i, '');
  const number = /\s(\d{1,2})$/.exec(word)?.[1];
  return number ? word[0] + number : word.slice(0, 2);
}
