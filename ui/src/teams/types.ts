import type { CharacterGroup, JournalEntry } from '../characters/types';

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
  /** Whether it was chosen for the maps, where the portrait is used otherwise. */
  pawn: boolean;
}

/** Someone who plays with a team. */
export interface Member extends PlayerRef {
  /** The character they play next. */
  characterId: string | null;
  /** Their last game with this team. */
  seenAt: string | null;
}

export interface TeamCharacter {
  id: string;
  name: string;
  /** In a few words: a craft, a house, a rank. */
  role: string;
  /** Id of one of the groups of the team. */
  group: string | null;
  /** Any player may take it. */
  everyone: boolean;
  players: PlayerRef[];
  medias: Media[];
}

export interface TeamSummary {
  id: string;
  name: string;
  /** Identifier of its game system. */
  game: string;
  /** Those of its game system. Most have none. */
  groups: CharacterGroup[];
  /** Whether the table knows its game system, which the sheets need. */
  hasSystem: boolean;
  players: Member[];
  characters: TeamCharacter[];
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
