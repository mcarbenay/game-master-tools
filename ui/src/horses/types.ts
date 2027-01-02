import { t } from '../i18n';

export interface HorseSeat {
  id: string;
  name: string;
  /** Of the board, from 0 to 3 in the order of the turns. */
  corner: number;
  /** -1 in the stable, up to 55 around the board, from 56 to 61 on the ladder, 62 once home. */
  horses: number[];
}

export interface HorseMove {
  horse: number;
  from: number;
  to: number;
  hitId: string | null;
  hitHorse: number | null;
}

/** The match. Nothing in it is secret. */
export interface HorseState {
  seats: HorseSeat[];
  turnId: string;
  /** While the player chooses a horse. */
  die: number | null;
  moves: HorseMove[];
  /** How many since the start. */
  throws: number;
  last: { playerId: string; face: number; move: HorseMove | null } | null;
  winnerId: string | null;
  step: number;
}

export const STABLE = -1;
export const AROUND = 56;
export const HOME = 62;

export const nameIn = ({ seats }: HorseState, id: string) => seats.find((seat) => seat.id === id)!.name;

export function moveName(state: HorseState, { from, to, hitId }: HorseMove) {
  const hit = hitId ? t` et renvoyer ${nameIn(state, hitId)}` : '';
  if (from === STABLE) return t`Sortir un cheval` + hit;
  if (to === HOME) return t`Arriver au centre`;
  return to >= AROUND ? t`Monter à la marche ${to - AROUND + 1}` : t`Avancer de ${to - from}` + hit;
}

/** What the last throw has done. */
export function lastLine(state: HorseState) {
  const { last, moves } = state;
  if (!last || moves.length > 0) return '';
  const name = nameIn(state, last.playerId);
  if (!last.move) return t`${name} a fait ${last.face} : aucun cheval ne peut avancer`;
  const { from, to, hitId } = last.move;
  if (hitId) return t`${name} renvoie un cheval de ${nameIn(state, hitId)} à l'écurie !`;
  if (from === STABLE) return t`${name} sort un cheval`;
  return to === HOME ? t`Un cheval de ${name} est arrivé !` : t`${name} a fait ${last.face}`;
}
