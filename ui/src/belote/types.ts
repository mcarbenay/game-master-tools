import { cardName, suitOf, valueOf } from '../games/PlayingCard';
import { t } from '../i18n';
import type { TrickState } from '../tricks/types';

export interface Declaration {
  playerId: string;
  kind: 'three' | 'four' | 'five' | 'square';
  card: string;
  points: number;
}

/** What everyone may know of the match. The first and the third seats are team 0, the others are team 1. */
export interface BeloteState extends TrickState {
  seats: { id: string; name: string; cards: number }[];
  target: number;
  dealerId: string;
  phase: 'bidding' | 'playing' | 'over';
  turnId: string | null;
  /** 1 for the suit of the card turned up, then 2. */
  round: number;
  turnUp: string | null;
  takerId: string | null;
  trump: string | null;
  /** Won by each team. */
  tricks: number[];
  royalId: string | null;
  /** 1 for "belote", 2 for "rebelote". */
  royalSaid: number;
  declarations: Declaration[];
  /** Points waiting since a tied deal. */
  held: number;
  scores: number[];
  /** null until the deal is over, or when everyone has passed. */
  result: { outcome: 'made' | 'inside' | 'tied'; points: number[]; gained: number[]; capot: number | null } | null;
  /** The team that has won the match. */
  winners: number | null;
}

const kinds: Record<Declaration['kind'], string> = { three: t`tierce`, four: t`cinquante`, five: t`cent`, square: t`carré` };

const ORDER = ['7', '8', '9', 'J', 'Q', 'K', '10', 'A'];
const TRUMP_ORDER = ['7', '8', 'Q', 'K', '10', 'A', '9', 'J'];

/** Trumps first, then a black suit after a red one. */
export function sorted(cards: string[], trump: string | null) {
  const suits = ['s', 'h', 'c', 'd'].sort((a, b) => Number(b === trump) - Number(a === trump));
  const rank = (card: string) => suits.indexOf(suitOf(card)) * 10 - (suitOf(card) === trump ? TRUMP_ORDER : ORDER).indexOf(valueOf(card));
  return [...cards].sort((a, b) => rank(a) - rank(b));
}

export const nameIn = ({ seats }: BeloteState, id: string) => seats.find((seat) => seat.id === id)!.name;

export const teamOf = ({ seats }: BeloteState, id: string) => seats.findIndex((seat) => seat.id === id) % 2;

export const teamName = ({ seats }: BeloteState, team: number) => t`${seats[team].name} et ${seats[team + 2].name}`;

export const declarationLine = (belote: BeloteState, { playerId, kind, card, points }: Declaration) =>
  t`${nameIn(belote, playerId)} : ${kinds[kind]}, ${cardName(card)}, ${points} points`;

/** "Belote" or "rebelote", while its card is on the table. */
export function royalIn({ royalId, royalSaid, trump }: BeloteState, cards: TrickState['trick']) {
  const said = cards.some(({ playerId, card }) => playerId === royalId && (card === `K${trump}` || card === `Q${trump}`));
  return said ? (royalSaid === 1 ? t`Belote !` : t`Rebelote !`) : null;
}

export function resultLines(belote: BeloteState) {
  const { result, takerId, held } = belote;
  if (!result || !takerId) return [t`Tout le monde a passé.`];
  const takers = teamOf(belote, takerId);
  const points = t`${result.points[takers]} points contre ${result.points[1 - takers]}.`;
  const lines = {
    made: t`${teamName(belote, takers)} ont réussi.`,
    inside: t`${teamName(belote, takers)} sont dedans.`,
    tied: t`Litige : ${held} points attendent la donne suivante.`,
  };
  return [lines[result.outcome], points, ...(result.capot === null ? [] : [t`Capot pour ${teamName(belote, result.capot)} !`])];
}
