import { useEffect, useState } from 'react';
import { t } from '../i18n';
import { Markdown } from '../storyteller/Markdown';
import { categoryName, factsOf, type GameSheet } from './catalog';

const noLore = new Map<string, never>();

/** What presents a game before it is played. */
export function GameDetails({ game, onPlay }: { game: GameSheet; onPlay: () => void }) {
  return (
    <article aria-label={game.name}>
      <header className="sheet-picture">
        {game.image && <img src={game.image} alt="" onError={(event) => (event.currentTarget.hidden = true)} />}
        <div>
          <p>{categoryName(game)}</p>
          <h1>{game.name}</h1>
        </div>
      </header>
      <div className="sheet-body is-single">
        <p className="vg-quiet">{[factsOf(game), ...(game.private ? [t`privé`] : [])].join(', ')}</p>
        <Description of={game.description} />
        <button type="button" className="vg-button is-primary" onClick={onPlay}>
          {t`Jouer`}
        </button>
      </div>
    </article>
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
