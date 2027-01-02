import { useState, type ReactNode } from 'react';
import { cardName } from '../games/PlayingCard';
import { t } from '../i18n';
import { HandCards } from './HandCards';

interface Props {
  /** Sorted. */
  cards: string[];
  /** null when it is not this player's turn. */
  playable: string[] | null;
  busy: boolean;
  onPlay: (card: string) => void;
  /** What may go with the card. */
  children?: ReactNode;
}

/** A card is touched once to choose it, and once more to play it: it cannot be taken back. */
export function PlayHand({ cards, playable, busy, onPlay, children }: Props) {
  const [chosen, setChosen] = useState<string | null>(null);
  const card = chosen && playable?.includes(chosen) ? chosen : null;
  return (
    <>
      <HandCards
        cards={cards}
        open={playable}
        chosen={card ? [card] : []}
        onTouch={(touched) => {
          if (touched !== card) setChosen(touched);
          else if (!busy) onPlay(touched);
        }}
      />
      {playable && children}
      {playable && (
        <button type="button" className="vg-button is-primary" disabled={!card || busy} onClick={() => card && onPlay(card)}>
          {card ? t`Jouer : ${cardName(card)}` : t`Choisis une carte`}
        </button>
      )}
    </>
  );
}
