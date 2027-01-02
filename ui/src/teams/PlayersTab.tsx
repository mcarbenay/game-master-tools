import { useState } from 'react';
import type { Remote } from '../ambiance/useRemote';
import type { RoomState } from '../people/types';
import { dayOf } from '../table/dates';
import { locale, t } from '../i18n';
import { CastName } from './Cast';
import { PlayerRound } from './PlayerRound';
import { Portrait } from './Portrait';
import type { Member, TeamSummary } from './types';

interface Props {
  team: TeamSummary;
  remote: Remote;
  room: RoomState;
  onOpen: (characterId: string) => void;
}

const listed = new Intl.ListFormat(locale, { type: 'conjunction' });

/** The people who play with this team, and what each of them plays. */
export function PlayersTab({ team, remote, room, onOpen }: Props) {
  const { people, send } = remote;
  const [adding, setAdding] = useState(false);
  const others = people.filter((person) => !person.gameMaster && !team.players.some((player) => player.id === person.id));
  const shared = team.characters.filter((one) => one.everyone).map((one) => one.name);

  return (
    <>
      <ul className="members">
        {team.players.map((player) => (
          <MemberRow key={player.id} player={player} team={team} remote={remote} present={room.present.includes(player.name)} onOpen={onOpen} />
        ))}
      </ul>
      {shared.length > 0 && (
        <p className="vg-quiet">
          {shared.length === 1 ? t`${shared[0]} peut être joué par tous.` : t`${listed.format(shared)} peuvent être joués par tous.`}
        </p>
      )}
      {adding || team.players.length === 0 ? (
        others.length > 0 ? (
          <div className="vg-group" role="group" aria-label={t`Ajouter un joueur`}>
            {others.map((person) => (
              <button
                key={person.id}
                type="button"
                className="vg-button"
                onClick={() => void send('AddPlayer', team.id, person.id).then(() => setAdding(false))}
              >
                {t`Ajouter ${person.name}`}
              </button>
            ))}
            {team.players.length > 0 && (
              <button type="button" className="vg-link" onClick={() => setAdding(false)}>
                {t`Annuler`}
              </button>
            )}
          </div>
        ) : (
          <p className="vg-quiet">{t`Tous ceux que la table connaît sont là. Les autres arrivent avec le QR code de l'écran partagé.`}</p>
        )
      ) : (
        <div>
          <button type="button" className="vg-button" onClick={() => setAdding(true)}>
            {t`Ajouter un joueur`}
          </button>
        </div>
      )}
    </>
  );
}

interface RowProps {
  player: Member;
  team: TeamSummary;
  remote: Remote;
  present: boolean;
  onOpen: (characterId: string) => void;
}

function MemberRow({ player, team, remote: { people, send }, present, onOpen }: RowProps) {
  const [sure, setSure] = useState(false);
  const { id, name, characterId, seenAt } = player;
  const own = team.characters.filter((one) => one.players.some((owner) => owner.id === id));
  const playable = [...own, ...team.characters.filter((one) => one.everyone && !own.includes(one))];

  return (
    <li>
      <PlayerRound player={player} people={people} large />
      <div className="member-name">
        <strong>{name}</strong>
        {present ? (
          <span className="vg-ready">{t`à table`}</span>
        ) : (
          <span className="vg-quiet">{seenAt ? t`vu le ${dayOf(seenAt)}` : t`pas encore venu`}</span>
        )}
      </div>
      <div>
        {playable.length > 0 && (
          <label className="vg-field">
            {t`Prochaine partie`}
            <select
              className="vg-input"
              value={characterId ?? ''}
              onChange={(event) => void send('SetPlaying', team.id, id, event.target.value)}
            >
              {characterId === null && <option value="">{t`À choisir`}</option>}
              {playable.map((one) => (
                <option key={one.id} value={one.id}>
                  {one.name}
                </option>
              ))}
            </select>
          </label>
        )}
      </div>
      <ul className="member-cast">
        {own.map((one) => (
          <li key={one.id}>
            <button type="button" className="cast-row" onClick={() => onOpen(one.id)}>
              <Portrait name={one.name} medias={one.medias} />
              <CastName name={one.name} role={one.role} />
            </button>
          </li>
        ))}
        {own.length === 0 && <li className="vg-quiet">{t`Aucun personnage à lui seul`}</li>}
      </ul>
      <button
        type="button"
        className="vg-link"
        aria-label={sure ? undefined : t`Retirer ${name} de l'équipe`}
        onClick={() => (sure ? void send('RemovePlayer', team.id, id) : setSure(true))}
      >
        {sure ? t`Oui, retirer ${name}` : t`Retirer`}
      </button>
    </li>
  );
}
