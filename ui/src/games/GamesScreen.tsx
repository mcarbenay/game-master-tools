import { useEffect, useRef, useState } from 'react';
import { simplify } from '../ambiance/search';
import type { Remote } from '../ambiance/useRemote';
import { ExtraSetup } from '../extras/ExtraSetup';
import { t } from '../i18n';
import { PrivateDoor } from '../locks/PrivateDoor';
import type { RoomState } from '../people/types';
import { Markdown } from '../storyteller/Markdown';
import { allGames, byCategory, categoryName, playersOf, type GameSheet } from './catalog';
import { GamePicture } from './GamePicture';

interface Props {
  room: RoomState;
  remote: Remote;
  onClose: () => void;
}

const noLore = new Map<string, never>();

/** The games that are not role-playing: the list, and what presents the chosen one. */
export function GamesScreen({ room, remote, onClose }: Props) {
  const [search, setSearch] = useState('');
  const games = allGames(remote.extras);
  const groups = byCategory(games.filter((game) => simplify(`${game.name} ${categoryName(game)}`).includes(simplify(search.trim()))));
  const found = groups.flatMap((group) => group.games);
  const [key, setKey] = useState<string | null>(null);
  const list = useRef<HTMLElement>(null);
  const [preparing, setPreparing] = useState(false);
  const chosen = games.find((game) => game.key === key); // It may have been removed since.
  const shown = chosen && found.includes(chosen) ? chosen : (found[0] ?? chosen ?? games[0]);
  useEffect(() => {
    window.scrollTo(0, 0);
  }, [key, preparing]);

  if (chosen && preparing) {
    const { setup } = chosen;
    const props = { room, remote, onClose: () => setPreparing(false) };
    if ('game' in setup) return <ExtraSetup {...props} packageId={setup.packageId} game={setup.game} />;
    return <setup.component {...props} />;
  }

  const play = (game: GameSheet) => {
    setKey(game.key);
    setPreparing(true);
  };

  return (
    <div className={chosen ? 'games vg has-choice' : 'games vg'}>
      <div className="games-top">
        <header className="vg-tablebar">
          <img className="vg-emblem" src="/emblem.svg" alt="" />
          <h1 className="vg-name">{t`Autres jeux`}</h1>
          <PrivateDoor locks={remote.locks} send={remote.send} />
          <button type="button" className="vg-button games-back" onClick={() => setKey(null)}>
            {t`Tous les jeux`}
          </button>
          <button type="button" className="vg-button games-home" onClick={onClose}>
            {t`Revenir à l'accueil`}
          </button>
        </header>
        {(!remote.connected || remote.error) && (
          <div className="vg-notice" role="alert">
            <p>{remote.error ?? t`Connexion perdue. Nouvelle tentative en cours…`}</p>
          </div>
        )}
      </div>
      <nav ref={list} className="games-list" aria-label={t`Autres jeux`}>
        <div className="games-search">
          <input
            type="search"
            className="vg-input"
            aria-label={t`Chercher un jeu`}
            placeholder={t`Chercher un jeu`}
            value={search}
            onChange={(event) => {
              setSearch(event.target.value);
              list.current?.scrollTo(0, 0);
              window.scrollTo(0, 0);
            }}
          />
        </div>
        {found.length === 0 && <p className="vg-quiet">{t`Aucun jeu ne correspond à la recherche.`}</p>}
        {groups.map((group) => (
          <section key={group.name}>
            <h2>{group.name}</h2>
            {group.games.map((game) => (
              <button key={game.key} type="button" aria-current={game === shown} onClick={() => setKey(game.key)}>
                <GamePicture game={game} />
                <span>
                  <strong>{game.name}</strong>
                  <span className="vg-quiet">
                    {playersOf(game)}
                    {game.minAge !== null && <>, {t`dès ${game.minAge} ans`}</>}
                  </span>
                </span>
              </button>
            ))}
          </section>
        ))}
      </nav>
      <main className="game-sheet" key={shown.key}>
        {shown.image && <img className="game-image" src={shown.image} alt="" onError={(event) => (event.currentTarget.hidden = true)} />}
        <div>
          <h2>{shown.name}</h2>
          <ul className="game-facts">
            <li>{playersOf(shown)}</li>
            {shown.minAge !== null && <li>{t`Dès ${shown.minAge} ans`}</li>}
            <li>{categoryName(shown)}</li>
            {shown.private && <li>{t`Privé`}</li>}
          </ul>
          <Description of={shown.description} />
          <button type="button" className="vg-button is-primary" onClick={() => play(shown)}>
            {t`Jouer`}
          </button>
        </div>
      </main>
    </div>
  );
}

function Description({ of }: { of: GameSheet['description'] }) {
  const address = of && 'address' in of ? of.address : null;
  const [read, setRead] = useState<string | null>(null);
  useEffect(() => {
    if (!address) return;
    const stop = new AbortController();
    fetch(address, { signal: stop.signal })
      .then((answer) => (answer.ok ? answer.text() : null))
      .then(setRead)
      .catch(() => {}); // The game can be played without it.
    return () => stop.abort();
  }, [address]);

  const text = of && 'text' in of ? of.text : read;
  return text ? <Markdown text={text} lore={noLore} onEntry={() => {}} /> : null;
}
