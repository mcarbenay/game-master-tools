import { useEffect, useState } from 'react';
import type { CharacterSheet, SheetState } from '../characters/types';
import { t } from '../i18n';
import type { AskRoom } from './useRoom';

interface Props {
  sheet: CharacterSheet;
  teamMedias: SheetState['teamMedias'];
  voices: SheetState['voices'];
  ask: AskRoom;
  onPrepare: () => void;
}

/** The sounds that the player launches out loud. They are prepared on another page. */
export function PlayerSounds({ sheet, teamMedias, voices, ask, onPrepare }: Props) {
  const wait = useCountdown(voices);
  const sounds = [...sheet.medias, ...teamMedias].filter((media) => media.kind === 'sound');

  return (
    <>
      {sounds.length > 0 && (
        <>
          <p className="vg-quiet" role="status">
            {voices.muted
              ? t`Le MJ a coupé les sons pour l'instant.`
              : wait > 0
                ? t`Prochain son dans ${wait} s.`
                : t`Touche un son : toute la table l'entend.`}
          </p>
          <div className="vg-pads">
            {sounds.map((sound) => (
              <button
                key={sound.id}
                type="button"
                className="vg-pad"
                disabled={voices.muted || wait > 0}
                onClick={() => void ask('PlaySound', sound.id)}
              >
                {sound.name}
              </button>
            ))}
          </div>
        </>
      )}
      {sounds.length === 0 && (
        <>
          <p>{t`${sheet.name} n'a pas encore de son.`}</p>
          <div>
            <button type="button" className="vg-button" onClick={onPrepare}>
              {t`Préparer mon personnage`}
            </button>
          </div>
        </>
      )}
    </>
  );
}

/** Seconds left, counted here: the server only says how many there were. */
function useCountdown(voices: SheetState['voices']) {
  const [wait, setWait] = useState(voices.wait);
  useEffect(() => {
    const end = Date.now() + voices.wait * 1000;
    const count = () => setWait(Math.max(0, Math.ceil((end - Date.now()) / 1000)));
    count();
    if (voices.wait === 0) return;
    const timer = window.setInterval(count, 500);
    return () => window.clearInterval(timer);
  }, [voices]);
  return wait;
}
