import type { RollTone } from '../characters/types';

/** How a die is made. */
export interface DieLook {
  body: string;
  /** Of the numbers and of the line around each face. */
  ink: string;
  /** From 0, plastic, to 1, metal. */
  metal: number;
  /** From 0, polished, to 1, matte. */
  rough: number;
  /** Six-sided dice have dots instead of numbers. */
  dots?: boolean;
}

/** A set of dice. Those that count, for good or bad, show it once they have stopped. */
export type DiceKit = Record<Exclude<RollTone, 'disaster'>, DieLook> & {
  /** The risk dice, while they roll and when they count. */
  risk?: { neutral: DieLook; good: DieLook };
};

/** The one of everybody for now: the violet and the gold of Viginti. */
export const vigintiKit: DiceKit = {
  neutral: { body: '#3d3796', ink: '#f7c56a', metal: 0.1, rough: 0.32 },
  good: { body: '#f2b53f', ink: '#2a1d52', metal: 0.45, rough: 0.3 },
  bad: { body: '#8f2230', ink: '#ffe1d6', metal: 0.1, rough: 0.35 },
  risk: {
    neutral: { body: '#1c1a22', ink: '#ff9a4d', metal: 0.2, rough: 0.3 },
    good: { body: '#ff8a3d', ink: '#2a1208', metal: 0.45, rough: 0.3 },
  },
};

/** For board games. */
export const dottedKit: DiceKit = {
  neutral: { ...vigintiKit.neutral, dots: true },
  good: { ...vigintiKit.good, dots: true },
  bad: { ...vigintiKit.bad, dots: true },
};

export function lookOf(kit: DiceKit, tone: RollTone, risk = false) {
  if (tone === 'disaster' || tone === 'bad') return kit.bad;
  return ((risk && kit.risk) || kit)[tone];
}
