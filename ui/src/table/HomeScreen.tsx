import { useEffect, useState } from 'react';
import type { Remote } from '../ambiance/useRemote';
import { CampaignCard } from './CampaignCard';
import { InstallPanel } from './InstallPanel';
import { TeamScreen } from '../teams/TeamScreen';
import { TeamsPanel } from '../teams/TeamsPanel';
import { Icon } from '../ambiance/Icon';
import type { RoomState } from '../people/types';
import { allGames } from '../games/catalog';
import { GamePicture } from '../games/GamePicture';
import { GamesScreen } from '../games/GamesScreen';
import type { TableStatus } from './types';
import { t } from '../i18n';

interface Props {
  table: TableStatus;
  room: RoomState;
  remote: Remote;
  updateReady: boolean;
  onSettings: () => void;
}

/** What every screen shows while nothing is being played. */
export function HomeScreen({ table, room, remote, updateReady, onSettings }: Props) {
  const { send, ask, connected, error } = remote;
  const [teamId, setTeamId] = useState<string | null>(null);
  const [choosing, setChoosing] = useState(false);
  const team = table.teams.find((one) => one.id === teamId);
  useEffect(() => {
    window.scrollTo(0, 0);
  }, [teamId, choosing]);

  if (team) return <TeamScreen key={team.id} team={team} table={table} remote={remote} closeLabel={t`Revenir à l'accueil`} onClose={() => setTeamId(null)} />;

  if (choosing) return <GamesScreen room={room} remote={remote} onClose={() => setChoosing(false)} />;

  return (
    <div className="home vg">
      <header className="vg-tablebar">
        <img className="vg-emblem" src="/emblem.svg" alt="" />
        <span className="vg-name">Viginti</span>
        {remote.locks.tableCode && (
          <button type="button" className="vg-button" onClick={() => void send('LockTable')}>
            <Icon name="lock" />
            {t`Verrouiller la table`}
          </button>
        )}
        <button type="button" className="vg-button" onClick={onSettings}>
          {updateReady ? t`Réglages : mise à jour disponible` : t`Réglages`}
        </button>
      </header>
      <main>
        <h1>{t`À quoi joue-t-on ?`}</h1>
        {(!connected || error) && (
          <div className="vg-notice" role="alert">
            <p>{error ?? t`Connexion perdue. Nouvelle tentative en cours…`}</p>
          </div>
        )}

        <section aria-labelledby="role-playing">
          <h2 id="role-playing">{t`Jeu de rôle`}</h2>
          <div className="campaigns">
            {table.campaigns.map((campaign) => (
              <CampaignCard key={campaign.id} campaign={campaign} teams={table.teams} send={send} ask={ask} />
            ))}
            {table.campaigns.length === 0 && (
              <p className="vg-quiet">{t`Aucune campagne sur la table. Installes-en une pour commencer.`}</p>
            )}
            <div className="campaign">
              <h3>{t`Sans campagne`}</h3>
              <p className="vg-quiet">{t`Les sons et les scènes rangés sur la table.`}</p>
              <div className="campaign-actions">
                <button type="button" className="vg-button" onClick={() => void send('Launch', null, null, null)}>
                  {t`Lancer l'ambiance seule`}
                </button>
              </div>
            </div>
          </div>
        </section>

        <div className="home-games">
          <InstallPanel table={table} send={send} />
          <TeamsPanel table={table} onOpen={setTeamId} />
          <section aria-labelledby="later">
            <h2 id="later">{t`Autres jeux`}</h2>
            <button type="button" className="home-later" onClick={() => setChoosing(true)}>
              <span className="game-pictures">
                {allGames(remote.extras)
                  .slice(-5)
                  .map((game) => (
                    <GamePicture key={game.key} game={game} />
                  ))}
              </span>
              <strong>{t`Choisir un jeu`}</strong>
              <span className="vg-quiet">{t`Cartes, dés, plateau : ${allGames(remote.extras).length} jeux sur la table.`}</span>
            </button>
          </section>
        </div>
        <p className="vg-quiet version">{t`Version ${room.version}`}</p>
      </main>
    </div>
  );
}
