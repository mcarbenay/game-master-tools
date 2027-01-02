import type { CSSProperties } from 'react';

interface Props {
  /** The cells it takes, once turned. */
  shape: string[];
  /** Of the picture, in quarters, clockwise. */
  turns: number;
  /** Address of its picture, or null. */
  image: string | null;
  name: string;
  blocking: boolean;
}

/** An item seen from above: its picture, or else its shape. It fills the box around it. */
export function ItemDrawing({ shape, turns, image, name, blocking }: Props) {
  const columns = shape[0].length;
  const rows = shape.length;
  if (image) {
    // A picture lying on its side takes the height of the box for its width.
    const lying = turns % 2 === 1;
    const style: CSSProperties = {
      width: lying ? `${(rows / columns) * 100}%` : '100%',
      height: lying ? `${(columns / rows) * 100}%` : '100%',
      transform: `translate(-50%, -50%) rotate(${turns * 90}deg)`,
    };
    return <img className="item-picture" src={image} alt="" draggable={false} style={style} />;
  }
  const label = widest(shape);
  return (
    <svg
      className={blocking ? 'item-shape is-blocking' : 'item-shape'}
      viewBox={`0 0 ${columns} ${rows}`}
      preserveAspectRatio="none"
      aria-hidden="true"
    >
      <path className="item-edge" d={outline(shape, 0.06)} />
      <path className="item-top" d={outline(shape, 0.13)} />
      <text x={label.x} y={label.y} dominantBaseline="central" textAnchor="middle" fontSize={Math.min(0.3, (1.3 * label.room) / name.length)}>
        {name}
      </text>
    </svg>
  );
}

/** Where the name fits best: the middle of the widest row of cells, or of a full rectangle. */
function widest(shape: string[]) {
  if (shape.every((row) => !row.includes('.'))) return { x: shape[0].length / 2, y: shape.length / 2, room: shape[0].length };
  return shape
    .flatMap((row, index) => [...row.matchAll(/#+/g)].map((run) => ({ x: run.index + run[0].length / 2, y: index + 0.5, room: run[0].length })))
    .reduce((best, run) => (run.room > best.room ? run : best));
}

/** The cells as a single shape, a little smaller than they are: each one joins its neighbours. */
function outline(shape: string[], gap: number) {
  const taken = (column: number, row: number) => shape[row]?.[column] === '#';
  const box = (column: number, row: number, width: number, height: number) =>
    `M${column + gap} ${row + gap}h${width - 2 * gap}v${height - 2 * gap}h${2 * gap - width}z`;
  return shape
    .flatMap((cells, row) =>
      [...cells].flatMap((_, column) => {
        if (!taken(column, row)) return [];
        const right = taken(column + 1, row);
        const below = taken(column, row + 1);
        return [
          box(column, row, 1, 1),
          right && box(column, row, 2, 1),
          below && box(column, row, 1, 2),
          right && below && taken(column + 1, row + 1) && box(column, row, 2, 2),
        ].filter((one) => one !== false);
      }),
    )
    .join('');
}
