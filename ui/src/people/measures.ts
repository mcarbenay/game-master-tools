import type { MapMeasure, ShownMap } from './types';
import { locale, t } from '../i18n';

type Scale = Pick<ShownMap, 'columns' | 'rows' | 'cellSize' | 'unit'>;
type Point = MapMeasure['from'];

/** Half of the opening of a cone: as in most games, it is about as wide at its end as it is long. */
const HALF_CONE = Math.PI / 6;

/** In cells, from one point of the map to another. */
function between(from: Point, to: Point, { columns, rows }: Scale) {
  const x = (to.x - from.x) * columns;
  const y = (to.y - from.y) * rows;
  return { x, y, length: Math.hypot(x, y) };
}

export function lengthOf({ from, to }: MapMeasure, scale: Scale) {
  const { length } = between(from, to, scale);
  const [value, unit] = scale.cellSize > 0 ? [length * scale.cellSize, scale.unit] : [length, ''];
  const told = value.toLocaleString(locale, { maximumFractionDigits: 1 });
  return scale.cellSize > 0 ? `${told} ${unit}`.trim() : value < 2 ? t`${told} case` : t`${told} cases`;
}

/** The outline of a measure, in cells. */
export function outlineOf({ kind, from, to }: MapMeasure, scale: Scale): string {
  const [x, y] = [from.x * scale.columns, from.y * scale.rows];
  const way = between(from, to, scale);
  const point = (dx: number, dy: number) => `${(x + dx).toFixed(3)} ${(y + dy).toFixed(3)}`;
  const { length } = way;
  if (length === 0) return '';
  if (kind === 'circle') return `M${point(-length, 0)}a${length} ${length} 0 1 0 ${2 * length} 0a${length} ${length} 0 1 0 ${-2 * length} 0z`;
  if (kind === 'cone') {
    const angle = Math.atan2(way.y, way.x);
    const edge = (side: number) => point(length * Math.cos(angle + side), length * Math.sin(angle + side));
    return `M${point(0, 0)}L${edge(-HALF_CONE)}A${length} ${length} 0 0 1 ${edge(HALF_CONE)}z`;
  }
  if (kind === 'line') {
    // One cell wide.
    const [sx, sy] = [-way.y / length / 2, way.x / length / 2];
    return `M${point(sx, sy)}L${point(way.x + sx, way.y + sy)}L${point(way.x - sx, way.y - sy)}L${point(-sx, -sy)}z`;
  }
  return `M${point(0, 0)}L${point(way.x, way.y)}`;
}

/** Whether a point of the map is in the zone. A ruler has none. */
export function isInside({ kind, from, to }: MapMeasure, point: Point, scale: Scale) {
  const way = between(from, to, scale);
  const there = between(from, point, scale);
  if (way.length === 0) return false;
  if (kind === 'circle') return there.length <= way.length;
  const along = (there.x * way.x + there.y * way.y) / way.length;
  if (kind === 'cone') return there.length <= way.length && (there.length === 0 || along / there.length >= Math.cos(HALF_CONE) - 1e-9);
  const aside = Math.abs(there.x * way.y - there.y * way.x) / way.length;
  return kind === 'line' && along >= 0 && along <= way.length && aside <= 0.5;
}
