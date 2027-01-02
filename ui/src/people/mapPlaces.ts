import type { CSSProperties } from 'react';

interface Grid {
  columns: number;
  rows: number;
}

interface Area {
  x: number;
  y: number;
  width: number;
  height: number;
}

const percent = (value: number) => `${value * 100}%`;

export const gridStyle = ({ columns, rows }: Grid) => ({ '--columns': columns, '--rows': rows }) as CSSProperties;

export const areaStyle = (area: Area): CSSProperties => ({
  left: percent(area.x),
  top: percent(area.y),
  width: percent(area.width),
  height: percent(area.height),
});

/** The part that the common screen shows in full: see « .map-frame » in the style. */
export const viewStyle = (view: Area | null) =>
  view
    ? ({
        '--view-width': view.width,
        '--view-height': view.height,
        '--view-x': view.x + view.width / 2,
        '--view-y': view.y + view.height / 2,
      } as CSSProperties)
    : undefined;

/** A token fills the cell that starts at its point. */
export const tokenStyle = ({ x, y }: { x: number; y: number }, { columns, rows }: Grid) =>
  areaStyle({ x, y, width: 1 / columns, height: 1 / rows });

/** What fits on a token: « cu » for « Le curé », « G2 » for « Goule 2 ». */
export function shortName(name: string) {
  const word = name.trim().replace(/^(le|la|les|un|une|des)\s+|^l['’]/i, '');
  const number = /\s(\d{1,2})$/.exec(word)?.[1];
  return number ? word[0] + number : word.slice(0, 2);
}
