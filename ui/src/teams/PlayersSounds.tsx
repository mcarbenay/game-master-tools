import { Icon } from '../ambiance/Icon';
import { Slider } from '../ambiance/Slider';
import type { Send } from '../ambiance/useRemote';
import type { CharactersState } from '../characters/types';
import { t } from '../i18n';

const waits = [0, 10, 30, 60, 120, 300];

/** What the game master decides for the sounds that the players launch. */
export function PlayersSounds({ voices, volume, send }: { voices: CharactersState['voices']; volume: number; send: Send }) {
  return (
    <div className="card players-sounds">
      <h3>{t`Sons des joueurs`}</h3>
      <MuteButton muted={voices.muted} label={t`Couper pour tous`} onMute={(muted) => void send('MuteSounds', null, muted)} />
      <label>
        {t`Attente entre deux sons`}
        <select className="vg-input" value={voices.cooldown} onChange={(event) => void send('SetSoundCooldown', Number(event.target.value))}>
          {[...new Set([...waits, voices.cooldown])].map((seconds) => (
            <option key={seconds} value={seconds}>
              {seconds === 0 ? t`Aucune` : seconds < 60 ? t`${seconds} s` : t`${seconds / 60} min`}
            </option>
          ))}
        </select>
      </label>
      <label>
        {t`Volume`}
        <Slider label={t`Volume des sons des joueurs`} value={volume} onChange={(value) => void send('SetVolume', 'voices', value)} />
      </label>
    </div>
  );
}

export function MuteButton({ muted, label, onMute }: { muted: boolean; label: string; onMute: (muted: boolean) => void }) {
  return (
    <button type="button" className="vg-button mute" aria-pressed={muted} aria-label={label} onClick={() => onMute(!muted)}>
      <Icon name="mute" />
      <span>{muted ? t`Sons coupés` : t`Couper les sons`}</span>
    </button>
  );
}
