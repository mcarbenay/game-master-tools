import type { CSSProperties } from 'react';
import type { TimerState } from './types';
import { clockOf, useTimeLeft } from './useTimeLeft';
import { t } from '../i18n';

/** Seconds during which the players are told that the time is up. */
export const OVER_STAYS = 30;

/** The time left, on a dial that empties. */
export function TimerDial({ timer, hideAfter }: { timer: TimerState; hideAfter?: number }) {
  const left = useTimeLeft(timer);
  if (hideAfter !== undefined && left <= -hideAfter) return null;
  const over = left <= 0;
  const fill = `${(Math.max(0, left) / timer.total) * 100}%`;
  return (
    <div className={`vg-dial timer${over ? ' is-over' : left <= 10 ? ' is-urgent' : ''}`} role="timer" aria-label={t`Minuteur`} style={{ '--fill': over ? '100%' : fill } as CSSProperties}>
      <strong>{over ? t`Terminé` : clockOf(left)}</strong>
    </div>
  );
}
