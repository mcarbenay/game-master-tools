import { useId } from 'react';
import { shortName } from './mapPlaces';
import { drawingOf } from './stateDrawings';
import type { TokenState } from './types';

interface Props {
  name: string;
  player: boolean;
  /** Address of its picture, or null. */
  image: string | null;
  states: TokenState[];
  chosen?: boolean;
  /** Whether it is their turn. */
  acting?: boolean;
}

/** Between two badges, in radians. */
const STEP = 0.68;
const at = (angle: number) => ({ x: 42 * Math.sin(angle), y: -42 * Math.cos(angle) });

/**
 * Someone on the map: their picture in a ring, with a badge for each state on its edge. What helps is above, what hinders below.
 * All of it is one drawing, which keeps its proportions even on an old television.
 */
export function Pawn({ name, player, image, states, chosen = false, acting = false }: Props) {
  const clip = useId();
  const good = states.filter((state) => state.good);
  const bad = states.filter((state) => !state.good);
  return (
    <svg className={`pawn${player ? ' is-players' : ''}${chosen ? ' is-chosen' : ''}`} viewBox="-50 -50 100 100" aria-hidden="true">
      {acting && <circle className="pawn-turn" r="53" />}
      <circle className="pawn-edge" r="47" />
      {image ? (
        <>
          <clipPath id={clip}>
            <circle r="41" />
          </clipPath>
          {/* The face of a portrait is rather at the top. */}
          <image href={image} x="-41" y="-41" width="82" height="82" preserveAspectRatio="xMidYMin slice" clipPath={`url(#${clip})`} />
        </>
      ) : (
        <>
          <circle className="pawn-plain" r="41" />
          <text y="2" textAnchor="middle" dominantBaseline="central">
            {shortName(name)}
          </text>
        </>
      )}
      <circle className="pawn-ring" r="41.5" />
      {good.length > 0 && <path className="pawn-good" d={arc(-1.25, 1.25)} />}
      {bad.length > 0 && <path className="pawn-bad" d={arc(Math.PI - 1.25, Math.PI + 1.25)} />}
      {good.map((state, index) => (
        <StateBadge key={state.id} state={state} {...at((index - (good.length - 1) / 2) * STEP)} />
      ))}
      {bad.map((state, index) => (
        // From left to right, as it is read.
        <StateBadge key={state.id} state={state} {...at(Math.PI - (index - (bad.length - 1) / 2) * STEP)} />
      ))}
    </svg>
  );
}

function arc(from: number, to: number) {
  const point = (angle: number) => `${41.5 * Math.sin(angle)} ${-41.5 * Math.cos(angle)}`;
  return `M${point(from)}A41.5 41.5 0 0 1 ${point(to)}`;
}

/** Round, 27 wide, around a point of the drawing it is in. */
function StateBadge({ state, x, y }: { state: TokenState; x: number; y: number }) {
  const { color, path } = drawingOf(state);
  return (
    <g className="state-badge" transform={`translate(${x} ${y})`}>
      <circle className="pawn-edge" r="13.5" />
      <circle r="12" fill={color} />
      {path ? (
        <path d={path} transform="scale(0.667) translate(-12 -12)" />
      ) : (
        <text y="1" textAnchor="middle" dominantBaseline="central">
          {state.name.slice(0, 1).toUpperCase()}
        </text>
      )}
      {state.count !== undefined && (
        <g className="state-count" transform="translate(10 9)">
          <rect x={-3 - 4 * `${state.count}`.length} y="-8" width={6 + 8 * `${state.count}`.length} height="16" rx="8" />
          <text y="1" textAnchor="middle" dominantBaseline="central">
            {state.count}
          </text>
        </g>
      )}
    </g>
  );
}

export function StateIcon({ state }: { state: TokenState }) {
  return (
    <svg className="pawn" viewBox="-14 -14 28 28" width="28" height="28" aria-hidden="true">
      <StateBadge state={state} x={0} y={0} />
    </svg>
  );
}
