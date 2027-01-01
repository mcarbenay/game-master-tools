import { useEffect, useState } from 'react';
import type { CharacterSheet, SheetState } from '../characters/types';
import { t } from '../i18n';
import { addOwnMedia } from '../teams/api';
import { Medias } from '../teams/Medias';
import type { AskRoom } from './useRoom';

interface Props {
  sheet: CharacterSheet;
  team: string | null;
  teamMedias: SheetState['teamMedias'];
  voices: SheetState['voices'];
  ask: AskRoom;
}

/** The sounds that the player launches out loud, then the pictures and the sounds of the character. */
export function PlayerMedias({ sheet, team, teamMedias, voices, ask }: Props) {
  const wait = useCountdown(voices);
  const sounds = [...sheet.medias, ...teamMedias].filter((media) => media.kind === 'sound');
  const pictures = teamMedias.filter((media) => media.kind === 'image');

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
      <h3>{sheet.name}</h3>
      <Medias
        medias={sheet.medias}
        owner={sheet.name}
        add={addOwnMedia}
        rename={(id, name) => void ask('RenameMedia', id, name)}
        remove={(id) => void ask('RemoveMedia', id)}
        choosePortrait={(id) => void ask('SetPortrait', id)}
      />
      {pictures.length > 0 && (
        <>
          <h3>{team}</h3>
          <div className="pictures">
            {pictures.map((picture) => (
              <a key={picture.id} href={picture.address} target="_blank" rel="noreferrer">
                <img src={picture.address} alt={picture.name} loading="lazy" />
              </a>
            ))}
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
