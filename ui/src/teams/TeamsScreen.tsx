import { useEffect, useRef, useState } from 'react';
import type { Remote } from '../ambiance/useRemote';
import type { RoomState } from '../people/types';
import { gameName, type TableStatus } from '../table/types';
import { t } from '../i18n';
import { CharacterPage } from './CharacterPage';
import { CharactersTab } from './CharactersTab';
import { ImportTeam } from './ImportTeam';
import { PlayersTab } from './PlayersTab';
import { RunsTab } from './RunsTab';
import { TeamSettings } from './TeamSettings';
import type { TeamSummary } from './types';

interface Props {
  table: TableStatus;
  remote: Remote;
  room: RoomState;
  onCampaign: ((id: string) => void) | null;
}

/** The teams of this table: who plays, with which characters, and what they have been through. */
export function TeamsScreen({ table, remote, room, onCampaign }: Props) {
  // The one that is playing, then the one that played last.
  const teams = [...table.teams].sort(
    (a, b) =>
      Number(b.id === table.active?.teamId) - Number(a.id === table.active?.teamId) ||
      (b.lastPlayed ?? '').localeCompare(a.lastPlayed ?? ''),
  );
  const [teamId, setTeamId] = useState<string | null>(null);
  const team = teams.find((one) => one.id === teamId) ?? teams[0];
  const content = useRef<HTMLElement>(null);

  return (
    <div className="with-menu">
      <nav aria-label={t`Équipes`}>
        {teams.map((one) => (
          <button
            key={one.id}
            type="button"
            className="vg-zone"
            aria-expanded={one === team}
            onClick={() => {
              setTeamId(one.id);
              requestAnimationFrame(() => content.current?.scrollIntoView({ block: 'start' }));
            }}
          >
            <strong>{one.name}</strong>
            <span>{gameName(one.game, table.campaigns.find((campaign) => campaign.game === one.game)?.system)}</span>
            <span className="vg-quiet">{countsOf(one)}</span>
          </button>
        ))}
        <ImportTeam />
      </nav>
      <main ref={content}>
        {team ? (
          <TeamPage key={team.id} team={team} table={table} remote={remote} room={room} onCampaign={onCampaign} />
        ) : (
          <p className="vg-quiet">{t`La première équipe se crée en lançant une campagne.`}</p>
        )}
      </main>
    </div>
  );
}

function countsOf({ players, characters }: TeamSummary) {
  if (players.length + characters.length === 0) return t`personne pour l'instant`;
  const who = players.length === 1 ? t`1 joueur` : t`${players.length} joueurs`;
  return `${who}, ${characters.length === 1 ? t`1 personnage` : t`${characters.length} personnages`}`;
}

type Tab = 'characters' | 'players' | 'runs' | 'settings';

function TeamPage({ team, table, remote, room, onCampaign }: Props & { team: TeamSummary }) {
  const [tab, setTab] = useState<Tab>('characters');
  const [characterId, setCharacterId] = useState<string | null>(null);
  const character = team.characters.find((one) => one.id === characterId);
  const top = useRef<HTMLElement>(null);
  useEffect(() => {
    top.current?.parentElement?.scrollTo(0, 0);
  }, [tab, characterId]);

  const open = (next: Tab, id: string | null = null) => {
    setTab(next);
    setCharacterId(id);
  };
  const link = (id: Tab, name: string, count?: number) => (
    <button type="button" aria-current={tab === id ? 'page' : undefined} onClick={() => open(id)}>
      {name} {count !== undefined && <span className="vg-quiet">{count}</span>}
    </button>
  );

  return (
    <article ref={top} className="team">
      <div className="page-head">
        <h1 className="vg-name">{team.name}</h1>
        <button type="button" className="vg-button" aria-pressed={tab === 'settings'} onClick={() => open('settings')}>
          {t`Modifier l'équipe`}
        </button>
      </div>
      <nav className="page-tabs" aria-label={team.name}>
        {link('characters', t`Personnages`, team.characters.length)}
        {link('players', t`Joueurs`, team.players.length)}
        {link('runs', t`Campagnes et journal`)}
      </nav>
      {tab === 'characters' &&
        (character ? (
          <CharacterPage key={character.id} team={team} character={character} remote={remote} onClose={() => setCharacterId(null)} />
        ) : (
          <CharactersTab team={team} remote={remote} onOpen={setCharacterId} />
        ))}
      {tab === 'players' && <PlayersTab team={team} remote={remote} room={room} onOpen={(id) => open('characters', id)} />}
      {tab === 'runs' && (
        <RunsTab
          team={team}
          table={table}
          journal={team.id === remote.characters.teamId ? remote.characters.journalVersion : 0}
          onCampaign={onCampaign}
        />
      )}
      {tab === 'settings' && <TeamSettings team={team} table={table} remote={remote} />}
    </article>
  );
}
