import type { CSSProperties } from 'react';
import { lengthOf, outlineOf } from './measures';
import type { MapMarks, ShownMap } from './types';

const at = ({ x, y }: { x: number; y: number }): CSSProperties => ({ left: `${x * 100}%`, top: `${y * 100}%` });

/** What the game master shows on the map for a moment: a distance, a zone, a finger. */
export function MarksLayer({ marks: { measure, pointer }, map }: { marks: MapMarks; map: Pick<ShownMap, 'columns' | 'rows' | 'cellSize' | 'unit'> }) {
  return (
    <>
      {measure && (
        <div className="map-marks">
          <svg viewBox={`0 0 ${map.columns} ${map.rows}`} preserveAspectRatio="none" aria-hidden="true">
            <path className={measure.kind === 'ruler' ? 'measure-ruler' : 'measure-zone'} d={outlineOf(measure, map)} vectorEffect="non-scaling-stroke" />
          </svg>
          <i className="measure-start" style={at(measure.from)} />
          <span className="measure-label" style={at({ x: (measure.from.x + measure.to.x) / 2, y: (measure.from.y + measure.to.y) / 2 })}>
            {lengthOf(measure, map)}
          </span>
        </div>
      )}
      {pointer && (
        <div className="map-marks">
          <i className="map-pointer" style={at(pointer)} />
        </div>
      )}
    </>
  );
}
