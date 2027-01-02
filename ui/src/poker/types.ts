import { t } from '../i18n';

export type PokerRank =
  | 'highCard' | 'pair' | 'twoPairs' | 'threeOfAKind' | 'straight' | 'flush' | 'fullHouse' | 'fourOfAKind' | 'straightFlush';

export interface PokerSeat {
  id: string;
  name: string;
  stack: number;
  /** Of this round. */
  bet: number;
  playing: boolean;
  folded: boolean;
  allIn: boolean;
  /** null unless everyone may see them. */
  cards: string[] | null;
}

/** What everyone may know of the match. A card is its value, then its suit: "Ts" is the ten of spades. */
export interface PokerState {
  /** In the order of the turns. */
  seats: PokerSeat[];
  dealerId: string;
  /** null once the hand is over. */
  turnId: string | null;
  hand: number;
  bigBlind: number;
  /** Hands after which the blinds double, 0 for never. */
  doubleEvery: number;
  pot: number;
  /** From here, for the player whose turn it is. */
  toCall: number;
  canRaise: boolean;
  minRaiseTo: number;
  maxRaiseTo: number;
  board: string[];
  wins: { playerId: string; chips: number; rank: PokerRank | null; best: string[] }[];
  /** Of the whole match. */
  winnerId: string | null;
  step: number;
}

/** What only this device receives. */
export interface OwnCards {
  hand: number;
  cards: string[];
  /** From the flop on. */
  rank: PokerRank | null;
}

export const rankNames: Record<PokerRank, string> = {
  highCard: t`Carte haute`,
  pair: t`Paire`,
  twoPairs: t`Double paire`,
  threeOfAKind: t`Brelan`,
  straight: t`Suite`,
  flush: t`Couleur`,
  fullHouse: t`Full`,
  fourOfAKind: t`Carré`,
  straightFlush: t`Quinte flush`,
};

/** One line for each winner of the hand. */
export const winsOf = ({ seats, wins }: PokerState) =>
  wins.map(({ playerId, chips, rank }) => {
    const name = seats.find((seat) => seat.id === playerId)!.name;
    return rank ? t`${name} gagne ${chips} : ${rankNames[rank]}` : t`${name} gagne ${chips}`;
  });

export function blindsOf({ hand, bigBlind, doubleEvery }: PokerState) {
  const blinds = t`Main ${hand}, blindes ${bigBlind / 2} / ${bigBlind}`;
  if (doubleEvery === 0) return blinds;
  const left = doubleEvery - ((hand - 1) % doubleEvery);
  return left === 1 ? t`${blinds}, doublées à la prochaine` : t`${blinds}, doublées dans ${left} mains`;
}
