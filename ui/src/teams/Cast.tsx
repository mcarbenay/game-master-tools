import type { ReactNode } from 'react';
import type { Person } from '../people/types';
import { t } from '../i18n';
import { byGroup } from './groups';
import { PlayerRound } from './PlayerRound';
import { Portrait } from './Portrait';
import type { TeamCharacter, TeamSummary } from './types';

interface Props {
  team: TeamSummary;
  characters: TeamCharacter[];
  people: Person[];
  onTouch: (character: TeamCharacter) => void;
  /** Said instead of who plays them. */
  badge?: (character: TeamCharacter) => ReactNode;
}

/** A company that may be long: by group, in a few columns. */
export function Cast({ team, characters, people, onTouch, badge }: Props) {
  return byGroup(team, characters).map((group) => (
    <section key={group.id ?? ''} className="cast" aria-label={group.name || t`Personnages`}>
      {group.name && (
        <h2>
          {group.name} <span className="vg-quiet">{group.characters.length}</span>
        </h2>
      )}
      <ul>
        {group.characters.map((one) => (
          <li key={one.id}>
            <button type="button" className="cast-row" onClick={() => onTouch(one)}>
              <Portrait name={one.name} medias={one.medias} />
              <CastName name={one.name} role={one.role} />
              {badge?.(one) ?? <PlayedBy character={one} people={people} />}
            </button>
          </li>
        ))}
      </ul>
    </section>
  ));
}

export const CastName = ({ name, role }: { name: string; role: string }) => (
  <span className="cast-name">
    <strong className="vg-name">{name}</strong>
    {role && <span className="vg-quiet">{role}</span>}
  </span>
);

function PlayedBy({ character: { players, everyone }, people }: { character: TeamCharacter; people: Person[] }) {
  if (everyone) return <span className="vg-quiet">{t`Tous`}</span>;
  return (
    <span className="rounds" role="img" aria-label={players.map((player) => player.name).join(', ') || t`Sans joueur`}>
      {players.map((player) => (
        <PlayerRound key={player.id} player={player} people={people} />
      ))}
    </span>
  );
}
