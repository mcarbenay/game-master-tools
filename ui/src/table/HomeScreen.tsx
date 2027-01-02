import { useEffect, useState } from 'react';
import type { Remote } from '../ambiance/useRemote';
import { CampaignCard } from './CampaignCard';
import { InstallPanel } from './InstallPanel';
import { TeamScreen } from '../teams/TeamScreen';
import { TeamsPanel } from '../teams/TeamsPanel';
import type { RoomState } from '../people/types';
import { BeloteSetup } from '../belote/BeloteSetup';
import { TarotSetup } from '../tarot/TarotSetup';
import { HorseSetup } from '../horses/HorseSetup';
import { ExtraSetup } from '../extras/ExtraSetup';
import { PokerSetup } from '../poker/PokerSetup';
import { YamsSetup } from '../yams/YamsSetup';
import type { TableStatus } from './types';
import { t } from '../i18n';

const setups = { yams: YamsSetup, poker: PokerSetup, belote: BeloteSetup, tarot: TarotSetup, horses: HorseSetup };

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
  const [game, setGame] = useState<keyof typeof setups | null>(null);
  /** A game of another application, by the ids of its package and its own. */
  const [extraId, setExtraId] = useState<[string, string] | null>(null);
  const extra = extraId && remote.extras.packages.find((one) => one.id === extraId[0])?.games.find((one) => one.id === extraId[1]);
  const team = table.teams.find((one) => one.id === teamId);
  useEffect(() => {
    window.scrollTo(0, 0);
  }, [teamId, game, extraId]);

  if (team) return <TeamScreen key={team.id} team={team} table={table} remote={remote} closeLabel={t`Revenir à l'accueil`} onClose={() => setTeamId(null)} />;

  if (extraId && extra) return <ExtraSetup packageId={extraId[0]} game={extra} room={room} remote={remote} onClose={() => setExtraId(null)} />;

  if (game) {
    const Setup = setups[game];
    return <Setup room={room} remote={remote} onClose={() => setGame(null)} />;
  }

  return (
    <div className="home vg">
      <header className="vg-tablebar">
        <img className="vg-emblem" src="/emblem.svg" alt="" />
        <span className="vg-name">Viginti</span>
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
            <div className="home-later">
              <button type="button" className="vg-button" onClick={() => setGame('yams')}>
                {t`Yams`}
              </button>
              <button type="button" className="vg-button" onClick={() => setGame('poker')}>
                {t`Poker Texas Hold'em`}
              </button>
              <button type="button" className="vg-button" onClick={() => setGame('belote')}>
                {t`Belote`}
              </button>
              <button type="button" className="vg-button" onClick={() => setGame('tarot')}>
                {t`Tarot`}
              </button>
              <button type="button" className="vg-button" onClick={() => setGame('horses')}>
                {t`Petits chevaux`}
              </button>
              {remote.extras.packages.flatMap((one) =>
                one.games.map(({ id, name }) => (
                  <button key={`${one.id} ${id}`} type="button" className="vg-button" onClick={() => setExtraId([one.id, id])}>
                    {name}
                  </button>
                )),
              )}
              <button type="button" className="vg-button" disabled>
                {t`Jeux de plateau : plus tard`}
              </button>
            </div>
          </section>
        </div>
        <p className="vg-quiet version">{t`Version ${room.version}`}</p>
      </main>
    </div>
  );
}
