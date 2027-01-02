import { t } from '../i18n';

export type YamsBox =
  | 'ones' | 'twos' | 'threes' | 'fours' | 'fives' | 'sixes'
  | 'threeOfAKind' | 'fourOfAKind' | 'fullHouse' | 'smallStraight' | 'largeStraight' | 'yams' | 'chance';

export interface YamsSheetState {
  id: string;
  name: string;
  /** Of the boxes already filled. */
  scores: Partial<Record<YamsBox, number>>;
  /** Sum of the six numbers, without the bonus. */
  upper: number;
  bonus: number;
  total: number;
}

/** A match, as the server tells it. The rules stay there. */
export interface YamsState {
  players: YamsSheetState[];
  turnId: string;
  throws: number;
  maxThrows: number;
  /** Changes with each throw and each box filled. */
  step: number;
  /** Five faces, or none before the first throw. */
  dice: number[];
  /** Ranks of the dice that the next throw leaves. */
  held: number[];
  /** What the dice are worth in each box still empty. */
  options: Partial<Record<YamsBox, number>>;
  last: { playerId: string; box: YamsBox; points: number } | null;
  /** Once it is finished. Several when they are equal. */
  winnerIds: string[];
}

interface Line {
  box: YamsBox;
  name: string;
  rule: string;
}

export const upperLines: Line[] = [
  { box: 'ones', name: t`As`, rule: t`Total des 1` },
  { box: 'twos', name: t`Deux`, rule: t`Total des 2` },
  { box: 'threes', name: t`Trois`, rule: t`Total des 3` },
  { box: 'fours', name: t`Quatre`, rule: t`Total des 4` },
  { box: 'fives', name: t`Cinq`, rule: t`Total des 5` },
  { box: 'sixes', name: t`Six`, rule: t`Total des 6` },
];

export const lowerLines: Line[] = [
  { box: 'threeOfAKind', name: t`Brelan`, rule: t`3 pareils : total` },
  { box: 'fourOfAKind', name: t`Carré`, rule: t`4 pareils : total` },
  { box: 'fullHouse', name: t`Full`, rule: t`3 et 2 pareils : 25` },
  { box: 'smallStraight', name: t`Petite suite`, rule: t`4 à la suite : 30` },
  { box: 'largeStraight', name: t`Grande suite`, rule: t`5 à la suite : 40` },
  { box: 'yams', name: t`Yams`, rule: t`5 pareils : 50` },
  { box: 'chance', name: t`Chance`, rule: t`Total des dés` },
];

export const lineOf = (box: YamsBox) => [...upperLines, ...lowerLines].find((line) => line.box === box)!;

/** Who won, in words. */
export function verdictOf({ players, winnerIds }: YamsState) {
  const winners = players.filter((player) => winnerIds.includes(player.id));
  if (players.length === 1) return t`${winners[0].total} points`;
  return winners.length > 1 ? t`Égalité : ${winners.map((one) => one.name).join(', ')}` : t`${winners[0].name} gagne !`;
}
