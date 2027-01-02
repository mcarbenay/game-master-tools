import { suitOf, valueOf } from '../games/PlayingCard';
import { locale, t } from '../i18n';
import type { TrickState } from '../tricks/types';

export type TarotBid = 'pass' | 'small' | 'guard' | 'guardWithout' | 'guardAgainst';

export interface TarotSeat {
  id: string;
  name: string;
  score: number;
  cards: number;
  bid: TarotBid | null;
  tricks: number;
  /** The trumps shown to everyone, or none. */
  handful: string[];
}

export interface TarotResult {
  made: boolean;
  /** Half points of the taker's side. */
  halves: number;
  ends: number;
  needed: number;
  margin: number;
  contract: number;
  petit: number;
  handful: number;
  slam: number;
  value: number;
  partnerId: string | null;
  /** By each seat. */
  gained: number[];
}

/** What everyone may know of the match. */
export interface TarotState extends TrickState {
  seats: TarotSeat[];
  /** How many of them make a match, or 0 to go on for ever. */
  deals: number;
  scored: number;
  dealerId: string;
  phase: 'bidding' | 'calling' | 'discarding' | 'playing' | 'over';
  turnId: string | null;
  takerId: string | null;
  bid: TarotBid;
  /** The king called, with five players. */
  called: string | null;
  /** null until the cards tell. */
  partnerId: string | null;
  /** Empty unless everyone may see it now. */
  dog: string[];
  dogSize: number;
  asideTrumps: string[];
  slam: boolean;
  lonePetit: boolean;
  result: TarotResult | null;
  finished: boolean;
}

export const bidNames: Record<TarotBid, string> = {
  pass: t`Passe`,
  small: t`Petite`,
  guard: t`Garde`,
  guardWithout: t`Garde sans le chien`,
  guardAgainst: t`Garde contre le chien`,
};
export const BIDS = Object.keys(bidNames) as TarotBid[];

const ORDER = ['1', '2', '3', '4', '5', '6', '7', '8', '9', '10', 'J', 'C', 'Q', 'K'];

/** Trumps first, from the highest to the excuse, then a black suit after a red one. */
export function sorted(cards: string[]) {
  const rank = (card: string) => 'tshcd'.indexOf(suitOf(card)) * 100 - (suitOf(card) === 't' ? Number(valueOf(card)) : ORDER.indexOf(valueOf(card)));
  return [...cards].sort((a, b) => rank(a) - rank(b));
}

export const nameIn = ({ seats }: TarotState, id: string) => seats.find((seat) => seat.id === id)!.name;

/** What a seat has said, then what it does. */
export function noteOf({ takerId, partnerId, bid }: TarotState, seat: TarotSeat) {
  if (seat.id === partnerId) return t`Associé`;
  if (takerId && seat.id === takerId) return bidNames[bid];
  return seat.bid && !partnerId ? bidNames[seat.bid] : '';
}

export function dealOf({ deals, scored, phase, result }: TarotState) {
  const number = scored + (phase === 'over' && result ? 0 : 1);
  return deals ? t`Donne ${number} sur ${deals}` : t`Donne ${number}`;
}

const signed = (points: number) => (points > 0 ? `+${points}` : `${points}`);

export function resultLines(tarot: TarotState) {
  const { result, takerId, bid, lonePetit } = tarot;
  if (!result || !takerId) return [lonePetit ? t`Un joueur a le petit pour seul atout : on redonne.` : t`Tout le monde a passé.`];
  const { made, halves, ends, needed, margin, contract, petit, handful, slam, value, partnerId } = result;
  const points = (halves / 2).toLocaleString(locale);
  return [
    made ? t`${bidNames[bid]} réussie de ${margin}` : t`${bidNames[bid]} chutée de ${-margin}`,
    t`${nameIn(tarot, takerId)} : ${points} points pour ${needed}, bouts : ${ends}`,
    ...(tarot.called ? [partnerId ? t`Associé : ${nameIn(tarot, partnerId)}` : t`Le preneur jouait seul.`] : []),
    [
      t`Contrat ${signed(contract)}`,
      petit !== 0 && t`petit au bout ${signed(petit)}`,
      handful !== 0 && t`poignée ${signed(handful)}`,
      slam !== 0 && t`chelem ${signed(slam)}`,
      petit + handful + slam !== 0 && t`total ${signed(value)}`,
    ]
      .filter(Boolean)
      .join(', '),
  ];
}

export function championsOf({ seats }: TarotState) {
  const best = Math.max(...seats.map((seat) => seat.score));
  const names = seats.filter((seat) => seat.score === best).map((seat) => seat.name);
  return names.length > 1 ? t`Égalité : ${names.join(', ')}` : t`${names[0]} gagne la partie !`;
}
