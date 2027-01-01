import type { JournalEntry } from '../characters/types';

export interface PlayerRef {
  id: string;
  name: string;
}

export interface Media {
  id: string;
  kind: 'image' | 'sound';
  name: string;
  address: string;
  /** Length of a sound. */
  seconds: number | null;
  /** Whether it stands for the character. */
  portrait: boolean;
}

export interface TeamSummary {
  id: string;
  name: string;
  /** Identifier of its game system. */
  game: string;
  characters: { id: string; name: string; players: PlayerRef[]; medias: Media[] }[];
  campaigns: { id: string; name: string; sessionId: string | null; lastPlayed: string | null }[];
  lastPlayed: string | null;
  /** When the workshop received it as it is now, or null. */
  sentAt: string | null;
  /** Those of the whole team. */
  medias: Media[];
}

export interface JournalLine {
  id: string;
  at: string;
  kind: 'game' | 'scene' | 'roll' | 'gauge' | 'note';
  /** The name of the campaign, of the scene, of the roll or of the gauge, or the note itself. */
  text: string;
  who: string | null;
  authorId: string | null;
  /** For the game master alone. */
  secret: boolean;
  session: string | null;
  present: string[] | null;
  reading: JournalEntry['reading'] | null;
  before: string | null;
  after: string | null;
}

/** The latest first. */
export interface JournalPage {
  lines: JournalLine[];
  more: boolean;
}
