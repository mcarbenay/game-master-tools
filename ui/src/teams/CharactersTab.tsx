import { useState } from 'react';
import { simplify } from '../ambiance/search';
import type { Remote } from '../ambiance/useRemote';
import { t } from '../i18n';
import { AddCharacter } from './AddCharacter';
import { Cast } from './Cast';
import { PlayerRound } from './PlayerRound';
import type { TeamSummary } from './types';

/** Everyone the team can play. */
export function CharactersTab({ team, remote, onOpen }: { team: TeamSummary; remote: Remote; onOpen: (id: string) => void }) {
  const { people, ask } = remote;
  const [search, setSearch] = useState('');
  const [playerId, setPlayerId] = useState<string | null>(null);
  const [adding, setAdding] = useState(false);
  const { characters, players } = team;
  const found = characters.filter(
    (one) =>
      (playerId === null || one.players.some((player) => player.id === playerId)) &&
      simplify(`${one.name} ${one.role}`).includes(simplify(search.trim())),
  );

  return (
    <>
      <div className="cast-tools">
        {characters.length > 0 && (
          <input
            type="search"
            className="vg-input"
            aria-label={t`Chercher un personnage`}
            placeholder={t`Chercher un personnage`}
            value={search}
            onChange={(event) => setSearch(event.target.value)}
          />
        )}
        {characters.length > 0 && players.length > 0 && (
          <div className="player-filter" role="group" aria-label={t`Joués par`}>
            <button type="button" aria-pressed={playerId === null} onClick={() => setPlayerId(null)}>
              {t`Tous`}
            </button>
            {players.map((player) => (
              <button key={player.id} type="button" aria-pressed={playerId === player.id} onClick={() => setPlayerId(player.id)}>
                <PlayerRound player={player} people={people} />
                {player.name}
              </button>
            ))}
          </div>
        )}
        <button type="button" className="vg-button" aria-expanded={adding} onClick={() => setAdding(!adding)}>
          {characters.length > 0 ? t`Ajouter` : t`Ajouter un personnage`}
        </button>
      </div>
      <AddCharacter open={adding} team={team} people={people} ask={ask} onClose={() => setAdding(false)} />
      {characters.length === 0 && !adding && (
        <p className="vg-quiet">{t`Chaque joueur crée son personnage sur son téléphone, ou tu l'ajoutes ici.`}</p>
      )}
      {characters.length > 0 && found.length === 0 && <p className="vg-quiet">{t`Aucun personnage ne correspond.`}</p>}
      <Cast team={team} characters={found} people={people} onTouch={(one) => onOpen(one.id)} />
    </>
  );
}
