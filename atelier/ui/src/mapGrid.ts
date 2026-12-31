import type { GameMap, MapPoint, MapRoom } from './api';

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

/** Unique inside its map. The browser's own generator does not work without HTTPS. */
export const newId = () => Math.random().toString(36).slice(2, 12);

/** What fits on a token: « cu » for « Le curé », « G2 » for « Goule 2 ». */
export function shortName(name: string) {
  const word = name.trim().replace(/^(le|la|les|un|une|des)\s+|^l['’]/i, '');
  const number = /\s(\d{1,2})$/.exec(word)?.[1];
  return number ? word[0] + number : word.slice(0, 2);
}
