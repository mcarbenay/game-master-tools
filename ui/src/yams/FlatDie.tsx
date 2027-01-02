import { DOTS } from '../dice/dots';

/** A die drawn flat. Without a face, it is still rolling. */
export function FlatDie({ face }: { face: number | null }) {
  return (
    <svg className={`flat-die${face ? '' : ' is-rolling'}`} viewBox="-10 -10 20 20" aria-hidden="true">
      <rect x="-9.5" y="-9.5" width="19" height="19" rx="4" />
      {face && DOTS[face].map(([x, y]) => <circle key={`${x} ${y}`} cx={x * 4.8} cy={y * 4.8} r="1.7" />)}
    </svg>
  );
}
