import { Icon } from '../ambiance/Icon';
import type { Send } from '../ambiance/useRemote';
import { t } from '../i18n';

const waits = [0, 10, 30, 60, 120, 300];

/** Set once, away from the game. */
export function SoundCooldown({ seconds: current, send }: { seconds: number; send: Send }) {
  return (
    <label className="vg-field">
      {t`Attente d'un joueur entre deux sons`}
      <select className="vg-input" value={current} onChange={(event) => void send('SetSoundCooldown', Number(event.target.value))}>
        {[...new Set([...waits, current])].map((seconds) => (
          <option key={seconds} value={seconds}>
            {seconds === 0 ? t`Aucune` : seconds < 60 ? t`${seconds} s` : t`${seconds / 60} min`}
          </option>
        ))}
      </select>
    </label>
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
