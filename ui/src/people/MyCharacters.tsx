import type { OwnMedias } from '../characters/types';
import { t } from '../i18n';
import { addOwnMedia } from '../teams/api';
import { Medias } from '../teams/Medias';
import type { AskRoom } from './useRoom';

interface Props {
  characters: OwnMedias[];
  ask: AskRoom;
  onClose: () => void;
}

/** What a player prepares at leisure, before a game or between two scenes. */
export function MyCharacters({ characters, ask, onClose }: Props) {
  return (
    <>
      <div className="zone-head">
        <h2>{t`Mes personnages`}</h2>
        <button type="button" className="vg-button is-primary" onClick={onClose}>
          {t`Revenir`}
        </button>
      </div>
      {characters.map(({ id, name, team, medias }) => (
        <section key={id} className="card">
          <div>
            <h3>{name}</h3>
            <p className="vg-quiet">{team}</p>
          </div>
          <Medias
            medias={medias}
            owner={name}
            edit={{
              add: (file) => addOwnMedia(id, file),
              rename: (media, next) => void ask('RenameMedia', media, next),
              remove: (media) => void ask('RemoveMedia', media),
              choosePortrait: (media) => void ask('SetPortrait', media),
              choosePawn: (media, chosen) => void ask('SetPawn', media, chosen),
            }}
          />
        </section>
      ))}
    </>
  );
}
