import { useEffect, useState } from 'react';
import { STABLE, type HorseState } from './types';

const SQUARE_MS = 170;

/**
 * Where the horses are to be drawn: the one that moves goes from square to square, once the die lies still.
 * A page that opens does not play the last move again.
 */
export function useRide({ seats, last, step }: HorseState, rolling: boolean) {
  const [done, setDone] = useState(step);
  const [passed, setPassed] = useState({ step, count: 0 });
  const move = last?.move;
  const moving = move && done !== step;
  const length = move ? (move.from === STABLE ? 1 : move.to - move.from) : 0;
  const count = passed.step === step ? passed.count : 0;

  useEffect(() => {
    if (done === step || rolling) return;
    if (!moving || count >= length) {
      setDone(step);
      return;
    }
    const timer = window.setTimeout(() => setPassed({ step, count: count + 1 }), SQUARE_MS);
    return () => window.clearTimeout(timer);
  }, [done, step, rolling, moving, count, length]);

  if (!moving) return { seats, riding: false };
  const place = count === 0 ? move.from : move.from === STABLE ? 0 : move.from + count;
  return {
    riding: true,
    seats: seats.map((seat) => ({
      ...seat,
      horses: seat.horses.map((now, horse) => {
        if (seat.id === last.playerId && horse === move.horse) return place;
        // Still there until the other one arrives.
        return seat.id === move.hitId && horse === move.hitHorse ? squareBefore(seats, last.playerId, move.to, seat.corner) : now;
      }),
    })),
  };
}

/** The place of the one sent back, counted from its own first square. */
function squareBefore(seats: HorseState['seats'], playerId: string, to: number, corner: number) {
  const mover = seats.find((seat) => seat.id === playerId)!;
  return (to + (mover.corner - corner) * 14 + 56) % 56;
}
