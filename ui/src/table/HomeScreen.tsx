import { useEffect, useRef, useState } from 'react';
import { simplify } from '../ambiance/search';
import type { Remote } from '../ambiance/useRemote';
import { ExtraSetup } from '../extras/ExtraSetup';
import { allGames, byCategory, categoryName, factsOf } from '../games/catalog';
import { GameDetails } from '../games/GameDetails';
import { GamePicture } from '../games/GamePicture';
import { locale, t } from '../i18n';
import { PrivateDoor } from '../locks/PrivateDoor';
import type { RoomState } from '../people/types';
import { AddCampaign } from './AddCampaign';
import { CampaignSheet } from './CampaignSheet';
import { Cover } from './Cover';
import { lastRunOf } from './runs';
import { gameName, smallCover, type InstalledCampaign, type TableStatus } from './types';

interface Props {
  table: TableStatus;
  room: RoomState;
  remote: Remote;
  /** What the list has selected: the id of a campaign, or the key of a game. null for the last one played. */
  chosen: string | null;
  onChoose: (key: string) => void;
}

/** Everything that can be played, in one list, and what presents the chosen one. */
export function HomeScreen({ table, room, remote, chosen, onChoose }: Props) {
  const { send } = remote;
  const [search, setSearch] = useState('');
  const [step, setStep] = useState<'list' | 'add' | 'prepare'>('list');
  const list = useRef<HTMLDivElement>(null);
  useEffect(() => {
    window.scrollTo(0, 0);
  }, [step, chosen]);

  const games = allGames(remote.extras);
  const campaigns = [...table.campaigns].sort(
    (a, b) => playedAt(table, b).localeCompare(playedAt(table, a)) || a.name.localeCompare(b.name, locale),
  );
  const game = games.find((one) => one.key === chosen);
  // What was chosen may have been removed since.
  const campaign = game ? undefined : (campaigns.find((one) => one.id === chosen) ?? campaigns[0]);
  const shownGame = game ?? (campaign ? undefined : games[0]);

  if (step === 'add') return <AddCampaign table={table} send={send} onClose={() => setStep('list')} />;
  if (step === 'prepare' && game) {
    const props = { room, remote, picture: game.thumbnail, onClose: () => setStep('list') };
    const { setup } = game;
    if ('game' in setup) return <ExtraSetup {...props} packageId={setup.packageId} game={setup.game} />;
    return <setup.component {...props} />;
  }

  const fits = (text: string) => simplify(text).includes(simplify(search.trim()));
  const nameOfSystem = (one: InstalledCampaign) => gameName(one.game, one.system);
  const found = campaigns.filter((one) => fits(`${one.name} ${nameOfSystem(one)}`));
  // In the order of the campaigns: the system played last comes first.
  const systems = [...new Set(found.map(nameOfSystem))];
  const categories = byCategory(games.filter((one) => fits(`${one.name} ${categoryName(one)}`)));

  return (
    <div className="home">
      <div className="home-list">
        <div className="home-search">
          <input
            type="search"
            className="vg-input"
            aria-label={t`Chercher une campagne ou un jeu`}
            placeholder={t`Chercher une campagne ou un jeu`}
            value={search}
            onChange={(event) => {
              setSearch(event.target.value);
              list.current?.scrollTo(0, 0);
            }}
          />
          <PrivateDoor locks={remote.locks} send={send} />
        </div>
        <nav ref={list} aria-label={t`Campagnes et jeux`}>
          {table.campaigns.length === 0 && (
            <p className="vg-quiet">{t`Aucune campagne sur la table. Ajoutes-en une pour commencer.`}</p>
          )}
          {systems.map((system) => (
            <section key={system}>
              <h2>{system}</h2>
              {found
                .filter((one) => nameOfSystem(one) === system)
                .map((one) => (
                  <button key={one.id} type="button" aria-current={one === campaign} onClick={() => onChoose(one.id)}>
                    <Cover className="thumb" address={smallCover(one.cover)} />
                    <span>
                      <strong>{one.name}</strong>
                      <span className="vg-quiet">{whereItIs(table, one)}</span>
                    </span>
                  </button>
                ))}
            </section>
          ))}
          {categories.map((group) => (
            <section key={group.name}>
              <h2>{group.name}</h2>
              {group.games.map((one) => (
                <button key={one.key} type="button" aria-current={one === shownGame} onClick={() => onChoose(one.key)}>
                  <GamePicture game={one} />
                  <span>
                    <strong>{one.name}</strong>
                    <span className="vg-quiet">{factsOf(one)}</span>
                  </span>
                </button>
              ))}
            </section>
          ))}
          {systems.length + categories.length === 0 && <p className="vg-quiet">{t`Rien ne correspond à la recherche.`}</p>}
        </nav>
        <div className="home-foot">
          <button type="button" className="vg-link" onClick={() => setStep('add')}>
            {t`Ajouter une campagne`}
          </button>
          <button
            type="button"
            className="vg-link"
            title={t`Les sons et les scènes rangés sur la table.`}
            onClick={() => void send('Launch', null, null, null)}
          >
            {t`Ambiance seule`}
          </button>
        </div>
      </div>
      <main className="home-sheet" key={campaign?.id ?? shownGame?.key}>
        {campaign && <CampaignSheet campaign={campaign} table={table} remote={remote} onAdd={() => setStep('add')} />}
        {shownGame && (
          <GameDetails
            game={shownGame}
            onPlay={() => {
              onChoose(shownGame.key);
              setStep('prepare');
            }}
          />
        )}
        <p className="vg-quiet home-version">{t`Version ${room.version}`}</p>
      </main>
    </div>
  );
}

const playedAt = (table: TableStatus, campaign: InstalledCampaign) => lastRunOf(table.teams, campaign.id)?.run.lastPlayed ?? '';

function whereItIs({ teams }: TableStatus, { id, sessions }: InstalledCampaign) {
  const last = lastRunOf(teams, id);
  if (!last) return t`Jamais jouée`;
  const index = sessions.findIndex((session) => session.id === last.run.sessionId);
  return index < 0 ? last.team.name : t`${last.team.name}, session ${index + 1}`;
}
