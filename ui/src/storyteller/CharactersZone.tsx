import { useState } from 'react';
import type { AppState } from '../ambiance/types';
import type { Ask, Send } from '../ambiance/useRemote';
import { GaugeTile } from '../characters/GaugeTile';
import { SheetEditor } from '../characters/SheetEditor';
import type { Person, RoomState } from '../people/types';
import { AddCharacter } from '../teams/AddCharacter';
import { CharacterOwners, playersText } from '../teams/CharacterOwners';
import { MasterMedias } from '../teams/MasterMedias';
import { portraitOf } from '../teams/Medias';
import { MuteButton, PlayersSounds } from '../teams/PlayersSounds';
import type { CharactersState, SystemPack } from '../characters/types';
import { t } from '../i18n';

interface Props {
  characters: CharactersState;
  system: SystemPack | null;
  people: Person[];
  send: Send;
  ask: Ask;
  state: AppState;
  room: RoomState;
}

/** The state of each character, and their sheets when needed. */
export function CharactersZone({ characters, system, people, send, ask, state, room }: Props) {
  const [openId, setOpenId] = useState<string | null>(null);
  const { sheets, teamId, voices, teamMedias } = characters;
  const medias = { send, voice: state.voice, live: true, shown: room.picture?.image ?? null };

  return (
    <section className="zone-body" aria-labelledby="zone-title">
      <h2 id="zone-title">{t`Personnages`}</h2>
      {teamId && <PlayersSounds voices={voices} volume={state.volumes.voices} send={send} />}
      {!characters.system && <NoSystem />}
      {characters.system && sheets.length === 0 && (
        <p>{t`L'équipe n'a pas encore de personnage. Chaque joueur crée le sien sur son téléphone, ou tu l'ajoutes ici.`}</p>
      )}
      {system &&
        sheets.map((sheet) => {
          const { id: characterId, players, name } = sheet;
          const portrait = portraitOf(sheet.medias);
          const playerIds = players.map((player) => player.id);
          const muted = playerIds.length > 0 && playerIds.every((id) => voices.mutedPlayers.includes(id));
          const unfolded = characterId === openId;
          const actions = {
            rename: (next: string) => void send('RenameCharacter', characterId, next),
            setTrait: (id: string, value: number) => void send('SetTrait', characterId, id, value),
            setGauge: (id: string, state: object) => void send('SetGauge', characterId, id, state),
          };
          return (
            <article key={characterId} className="card">
              <div className="zone-head">
                {portrait && <img className="portrait" src={portrait} alt="" />}
                <h3>{name}</h3>
                <span className="vg-quiet">{playersText(players)}</span>
                {playerIds.length > 0 && (
                  <MuteButton
                    muted={muted}
                    label={t`Couper les sons de ${playersText(players)}`}
                    onMute={(next) => void send('MuteSounds', playerIds, next)}
                  />
                )}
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
                  {sheet.medias.length > 0 && (
                    <>
                      <h4 className="label">{t`Images et sons`}</h4>
                      <MasterMedias {...medias} teamId={teamId!} characterId={characterId} owner={name} medias={sheet.medias} />
                    </>
                  )}
                  <CharacterOwners id={characterId} name={name} players={players} people={people} send={send} />
                </>
              )}
            </article>
          );
        })}
      {system && teamId && <AddCharacter teamId={teamId} people={people} ask={ask} />}
      {teamId && teamMedias.length > 0 && (
        <article className="card">
          <h3>{t`Images et sons de l'équipe`}</h3>
          <MasterMedias {...medias} teamId={teamId} characterId={null} owner={t`l'équipe`} medias={teamMedias} />
        </article>
      )}
    </section>
  );
}

export const NoSystem = () => (
  <p className="vg-quiet">
    {t`Cette partie n'a pas de système de jeu. Il se choisit dans l'atelier, à la page « Présentation » de la campagne, puis s'installe avec elle.`}
  </p>
);
