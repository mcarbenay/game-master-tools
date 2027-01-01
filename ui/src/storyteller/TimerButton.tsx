import { Icon } from '../ambiance/Icon';
import type { TimerState } from '../table/types';
import { clockOf, useTimeLeft } from '../table/useTimeLeft';
import { t } from '../i18n';

interface Props {
  timer: TimerState | null;
  open: boolean;
  onToggle: () => void;
}

/** Always within reach: the time left takes the place of the word. */
export function TimerButton({ timer, ...button }: Props) {
  return timer ? <Ticking timer={timer} {...button} /> : <Plain label={t`Minuteur`} {...button} />;
}

function Ticking({ timer, ...button }: Props & { timer: TimerState }) {
  const left = useTimeLeft(timer);
  return <Plain label={clockOf(Math.max(0, left))} running {...button} />;
}

function Plain({ label, running = false, open, onToggle }: Omit<Props, 'timer'> & { label: string; running?: boolean }) {
  return (
    <button
      type="button"
      className={`vg-button${running ? ' is-running' : ''}`}
      aria-label={running ? t`Minuteur : ${label}` : label}
      aria-expanded={open}
      onClick={onToggle}
    >
      <Icon name="timer" />
      <span>{label}</span>
    </button>
  );
}
