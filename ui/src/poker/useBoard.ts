import { useEffect, useState } from 'react';
import type { PokerState } from './types';

const FLOP_MS = 300;
/** Slower after the flop: when everyone is all in, these cards decide. */
const CARD_MS = 1300;

/** The cards turn one by one, and nothing of the result shows before the last one. A page that opens does not wait. */
export function useBoard(poker: PokerState) {
  const { board, seats, wins } = poker;
  const [turned, setTurned] = useState(board.length);

  useEffect(() => {
    if (turned === board.length) return;
    const wait = turned > board.length ? 0 : turned < 3 ? FLOP_MS : CARD_MS;
    const timer = window.setTimeout(() => setTurned(turned > board.length ? 0 : turned + 1), wait);
    return () => window.clearTimeout(timer);
  }, [turned, board.length]);

  const visible = Math.min(turned, board.length);
  const ready = visible === board.length;
  const held = ready ? [] : wins;
  return {
    board: board.slice(0, visible),
    ready,
    over: ready && wins.length > 0,
    /** The chips won arrive with the result. */
    seats: seats.map((seat) => ({ ...seat, stack: seat.stack - (held.find((win) => win.playerId === seat.id)?.chips ?? 0) })),
  };
}
