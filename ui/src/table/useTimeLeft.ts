import { useEffect, useState } from 'react';
import type { TimerState } from './types';

/** To call when the timer arrives: the server only says how many seconds are left when something changes. */
export const received = (timer: TimerState | null): TimerState | null => timer && { ...timer, at: performance.now() };

/** Whole seconds left, counted from the last news of the server. */
export function useTimeLeft({ left, running, at }: TimerState): number {
  const [, redraw] = useState(0);
  useEffect(() => {
    if (!running) return;
    const timer = window.setInterval(() => redraw((n) => n + 1), 200);
    return () => window.clearInterval(timer);
  }, [running]);
  return Math.ceil(running ? left - (performance.now() - at) / 1000 : left);
}

export function clockOf(seconds: number): string {
  const two = (value: number) => String(value).padStart(2, '0');
  const hours = Math.floor(seconds / 3600);
  const minutes = Math.floor(seconds / 60) % 60;
  return hours ? `${hours}:${two(minutes)}:${two(seconds % 60)}` : `${minutes}:${two(seconds % 60)}`;
}
