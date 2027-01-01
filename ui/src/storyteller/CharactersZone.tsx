import { useState } from 'react';
import type { Send } from '../ambiance/useRemote';
import { GaugeTile } from '../characters/GaugeTile';
import { SheetEditor } from '../characters/SheetEditor';
import type { Person } from '../people/types';
import { AddCharacter } from '../teams/AddCharacter';
import { CharacterOwners, playersText } from '../teams/CharacterOwners';
import type { CharactersState, SystemPack } from '../characters/types';
import { t } from '../i18n';

interface Props {
  characters: CharactersState;
  system: SystemPack | null;
  people: Person[];
  send: Send;
}

/** The state of each character, and their sheets when needed. */
export function CharactersZone({ characters, system, people, send }: Props) {
  const [openId, setOpenId] = useState<string | null>(null);
  const { sheets } = characters;

  return (
    <section className="zone-body" aria-labelledby="zone-title">
      <h2 id="zone-title">{t`Personnages`}</h2>
      {!characters.system && <NoSystem />}
      {characters.system && sheets.length === 0 && (
        <p>{t`L'équipe n'a pas encore de personnage. Chaque joueur crée le sien sur son téléphone, ou tu l'ajoutes ici.`}</p>
      )}
      {system &&
        sheets.map((sheet) => {
          const { id: characterId, players, name } = sheet;
          const unfolded = characterId === openId;
          const actions = {
            rename: (next: string) => void send('RenameCharacter', characterId, next),
            setTrait: (id: string, value: number) => void send('SetTrait', characterId, id, value),
            setGauge: (id: string, state: object) => void send('SetGauge', characterId, id, state),
          };
          return (
            <article key={characterId} className="card">
              <div className="zone-head">
                <h3>{name}</h3>
                <span className="vg-quiet">{playersText(players)}</span>
                <button
                  type="button"
                  className="vg-button"
                  aria-expanded={unfolded}
                  aria-label={unfolded ? t`Fermer la fiche de ${name}` : t`Ouvrir la fiche de ${name}`}
                  onClick={() => setOpenId(unfolded ? null : characterId)}
                >
                  {unfolded ? t`Fermer` : t`Fiche`}
                </button>
              </div>
              <div className="gauges">
                {system.gauges.map((gauge) => (
                  <GaugeTile
                    key={gauge.id}
                    gauge={gauge}
                    state={sheet.gauges[gauge.id]}
                    onChange={(state) => actions.setGauge(gauge.id, state)}
                  />
                ))}
              </div>
              {unfolded && (
                <>
                  <SheetEditor system={system} sheet={sheet} actions={actions} />
                  <CharacterOwners id={characterId} name={name} players={players} people={people} send={send} />
                </>
              )}
            </article>
          );
        })}
      {system && characters.teamId && <AddCharacter teamId={characters.teamId} people={people} send={send} />}
    </section>
  );
}

export const NoSystem = () => (
  <p className="vg-quiet">
    {t`Cette partie n'a pas de système de jeu. Il se choisit dans l'atelier, à la page « Présentation » de la campagne, puis s'installe avec elle.`}
  </p>
);
