import { useEffect, useState } from 'react';
import type { TrickState } from './types';

const LOOK_MS = 1800;

/** A whole trick stays long enough to be seen, even when the next card is already there. A page that opens does not wait. */
export function useTrick({ deal, trick, lastTrick, lastWinnerId }: TrickState) {
  const last = lastTrick.length > 0 ? `${deal} ${lastTrick.map((played) => played.card).join(' ')}` : '';
  const [seen, setSeen] = useState(last);
  useEffect(() => {
    const timer = window.setTimeout(() => setSeen(last), LOOK_MS);
    return () => window.clearTimeout(timer);
  }, [last]);

  const ready = last === '' || seen === last;
  const whole = !ready || trick.length === 0;
  return {
    /** Whether the next card, or the result, may show. */
    ready,
    cards: whole ? lastTrick : trick,
    /** Of the trick shown, once it is whole. */
    winnerId: whole ? lastWinnerId : null,
  };
}
