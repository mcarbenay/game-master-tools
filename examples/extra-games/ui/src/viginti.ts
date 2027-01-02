/** What /kit/viginti.js gives to a page. T and M: what the game says to everyone, and to each player. */
export interface MatchState<T, M> {
  language: 'fr' | 'en';
  /** null on the common screen. */
  me: { id: string; name: string; gameMaster: boolean } | null;
  /** In the order around the table. */
  players: { id: string; name: string }[];
  /** One more after each move. */
  step: number;
  table: T;
  /** null on the common screen, and for someone who does not play. */
  mine: M | null;
  finished: boolean;
}

interface Viginti {
  onState<T, M>(listener: (state: MatchState<T, M>) => void): () => void;
  /** False when the move was refused: the table shows why. */
  play(move: unknown): Promise<boolean>;
}

declare global {
  interface Window {
    viginti: Viginti;
  }
}

export const viginti = window.viginti;
