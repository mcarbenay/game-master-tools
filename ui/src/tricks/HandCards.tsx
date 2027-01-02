import { PlayingCard } from '../games/PlayingCard';

interface Props {
  cards: string[];
  /** Those that may be touched. null when nothing is asked: none of them is dimmed. */
  open: string[] | null;
  chosen: string[];
  onTouch: (card: string) => void;
}

/** The cards of this player. */
export const HandCards = ({ cards, open, chosen, onTouch }: Props) => (
  <div className="hand">
    {cards.map((card) => (
      <button
        key={card}
        type="button"
        disabled={!open?.includes(card)}
        aria-pressed={chosen.includes(card)}
        onClick={() => onTouch(card)}
      >
        <PlayingCard card={card} dim={open !== null && !open.includes(card)} />
      </button>
    ))}
  </div>
);
