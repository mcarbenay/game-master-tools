import { useState } from 'react';
import type { GameSheet } from './catalog';

/** The small picture of a game, or its first letter. */
export function GamePicture({ game: { name, thumbnail } }: { game: GameSheet }) {
  const [broken, setBroken] = useState<string | null>(null);
  return thumbnail && thumbnail !== broken ? (
    <img className="game-picture" src={thumbnail} alt="" loading="lazy" onError={() => setBroken(thumbnail)} />
  ) : (
    <span className="game-picture" aria-hidden="true">
      {name.charAt(0)}
    </span>
  );
}
