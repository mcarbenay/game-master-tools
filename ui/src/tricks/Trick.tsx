import { PlayingCard } from '../games/PlayingCard';
import type { PlayedCard } from './types';

interface Props {
  cards: PlayedCard[];
  winnerId: string | null;
  nameOf: (id: string) => string;
}

/** On a phone: the cards on the table, in the order in which they came. */
export const Trick = ({ cards, winnerId, nameOf }: Props) => (
  <ol className="trick">
    {cards.map(({ playerId, card }) => (
      <li key={card} className={playerId === winnerId ? 'is-winner' : undefined}>
        <PlayingCard card={card} dim={winnerId !== null && playerId !== winnerId} />
        <span>{nameOf(playerId)}</span>
      </li>
    ))}
  </ol>
);
