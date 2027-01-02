import { useState } from 'react';
import type { Send } from '../ambiance/useRemote';
import type { TimerState } from '../table/types';
import { useTimeLeft } from '../table/useTimeLeft';
import { TimerDial } from '../table/TimerDial';
import { t } from '../i18n';

const presets = [1, 2, 5, 10];
const MAX_MINUTES = 24 * 60;

interface Props {
  timer: TimerState | null;
  send: Send;
  /** Another length is only asked for when wanted. */
  compact?: boolean;
}

/** Starts a timer, then holds it. */
export function TimerPanel({ timer, send, compact = false }: Props) {
  const [other, setOther] = useState(false);
  const [shown, setShown] = useState(true);
  const [minutes, setMinutes] = useState('');
  const start = (wanted: number) => {
    void send('StartTimer', Math.round(wanted * 60), shown);
    setMinutes('');
    setOther(false);
  };
  const typed = Number(minutes.replace(',', '.'));

  return (
    <div className="stack timer-panel">
      {timer ? (
        <Running timer={timer} send={send} />
      ) : (
        <>
          <div className="vg-group" role="group" aria-label={t`Durée`}>
            {presets.map((preset) => (
              <button
                key={preset}
                type="button"
                className="vg-button"
                aria-label={compact ? t`${preset} min` : undefined}
                onClick={() => start(preset)}
              >
                {compact ? preset : t`${preset} min`}
              </button>
            ))}
            {compact && <span aria-hidden="true">{t`min`}</span>}
            {compact && (
              <button type="button" className="vg-link" aria-expanded={other} onClick={() => setOther(!other)}>
                {t`Autre`}
              </button>
            )}
          </div>
          <form
            className="input-row"
            hidden={compact && !other}
            onSubmit={(event) => {
              event.preventDefault();
              if (typed > 0 && typed <= MAX_MINUTES) start(typed);
            }}
          >
            <input
              className="vg-input"
              inputMode="decimal"
              aria-label={t`Autre durée, en minutes`}
              placeholder={t`Autre durée, en minutes`}
              value={minutes}
              onChange={(event) => setMinutes(event.target.value)}
            />
            <button type="submit" className="vg-button" disabled={!(typed > 0 && typed <= MAX_MINUTES)}>
              {t`Démarrer`}
            </button>
          </form>
        </>
      )}
      <label className="vg-check">
        <input
          type="checkbox"
          checked={timer?.shown ?? shown}
          onChange={(event) => {
            setShown(event.target.checked);
            if (timer) void send('ShowTimer', event.target.checked);
          }}
        />
        {t`Visible des joueurs`}
      </label>
    </div>
  );
}

function Running({ timer, send }: { timer: TimerState; send: Send }) {
  const over = useTimeLeft(timer) <= 0;
  return (
    <>
      <TimerDial timer={timer} />
      <div className="vg-group">
        {!over && (
          <button type="button" className="vg-button" onClick={() => void send('PauseTimer', timer.running)}>
            {timer.running ? t`Suspendre` : t`Reprendre`}
          </button>
        )}
        <button type="button" className="vg-button" onClick={() => void send('AddTime', 60)}>
          {t`+ 1 min`}
        </button>
        <button type="button" className="vg-button" onClick={() => void send('StopTimer')}>
          {over ? t`Retirer` : t`Arrêter`}
        </button>
      </div>
    </>
  );
}
