export interface PlayedCard {
  playerId: string;
  card: string;
}

/** What only this device receives. */
export interface OwnHand {
  /** Of the match, when it was sent. */
  step: number;
  cards: string[];
  /** Empty when it is someone else's turn. */
  playable: string[];
  /** At the tarot, the points of the handful that may be announced now, or 0. */
  handful: number;
}

/** What the games of tricks have in common. */
export interface TrickState {
  deal: number;
  step: number;
  trick: PlayedCard[];
  lastTrick: PlayedCard[];
  lastWinnerId: string | null;
}
