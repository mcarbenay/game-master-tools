import { useEffect, useState } from 'react';
import { Icon } from './Icon';
import { Slider } from './Slider';
import type { AppState, Sound } from './types';
import type { Send } from './useRemote';

const clock = (seconds: number) =>
  `${Math.floor(seconds / 60)}:${String(Math.floor(seconds % 60)).padStart(2, '0')}`;

/** The server sends a position at each change; between two changes the screen counts by itself. */
function usePosition(music: AppState['music'], receivedAt: number) {
  const [now, setNow] = useState(() => performance.now());
  const running = music !== null && !music.paused;
  useEffect(() => {
    if (!running) return;
    const timer = window.setInterval(() => setNow(performance.now()), 500);
    return () => window.clearInterval(timer);
  }, [running]);
  if (!music) return 0;
  const position = music.position + (music.paused ? 0 : Math.max(0, now - receivedAt) / 1000);
  return music.duration > 0 ? position % music.duration : position;
}

interface Props {
  state: AppState;
  receivedAt: number;
  sounds: Sound[];
  send: Send;
}

export function Transport({ state, receivedAt, sounds, send }: Props) {
  const { music } = state;
  const position = usePosition(music, receivedAt);
  const name = music ? (sounds.find((s) => s.id === music.soundId)?.name ?? 'Musique') : 'Aucune musique';

  return (
    <footer className="transport">
      <div className="now">
        <strong>{name}</strong>
        {music && (
          <>
            <span className="time">
              {clock(position)} / {clock(music.duration)}
            </span>
            <progress value={position} max={music.duration || 1} aria-label="Avancement de la musique" />
          </>
        )}
      </div>
      <div className="buttons">
        <button
          type="button"
          className="icon"
          disabled={!music}
          aria-label={music?.paused ? 'Reprendre la musique' : 'Mettre la musique en pause'}
          onClick={() => void send('PauseMusic', !music?.paused)}
        >
          <Icon name={music?.paused ? 'play' : 'pause'} />
        </button>
        <button
          type="button"
          className="icon"
          disabled={!music}
          aria-label="Arrêter la musique"
          onClick={() => void send('StopMusic')}
        >
          <Icon name="stop" />
        </button>
        <button
          type="button"
          className="icon"
          aria-label="Répéter la musique"
          aria-pressed={state.loopMusic}
          onClick={() => void send('SetLoopMusic', !state.loopMusic)}
        >
          <Icon name="loop" />
        </button>
      </div>
      <label className="master">
        <span>Volume général</span>
        <Slider
          label="Volume général"
          value={state.volumes.master}
          onChange={(value) => void send('SetVolume', 'master', value)}
        />
      </label>
      <button type="button" className="silence" onClick={() => void send('Silence')}>
        <Icon name="mute" />
        Tout couper
      </button>
    </footer>
  );
}
