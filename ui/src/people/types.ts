import type { PublicRoll } from '../characters/types';
import type { TimerState } from '../table/types';
import type { ExtraState } from '../extras/types';
import type { Language } from '../i18n';
import type { BeloteState } from '../belote/types';
import type { HorseState } from '../horses/types';
import type { PokerState } from '../poker/types';
import type { TarotState } from '../tarot/types';
import type { YamsState } from '../yams/types';

export interface Person {
  id: string;
  name: string;
  gameMaster: boolean;
}

export type ScreenMode = 'scene' | 'map' | 'join' | 'black';

/** Measures go from 0 to 1 across the map. The point of a token is the top left corner of its cell. */
export interface ShownMap {
  columns: number;
  rows: number;
  image: string | null;
  /** Some of it was revealed by hand: the picture tells what is seen, the rooms do not. */
  freehand: boolean;
  /** The length of the side of a cell, or 0 when distances are told in cells. */
  cellSize: number;
  unit: string;
  rooms: ShownRoom[];
  /** The last ones lie above the others. */
  items: ShownItem[];
  tokens: ShownToken[];
  /** The part that fills the common screen. */
  view: { x: number; y: number; width: number; height: number } | null;
  /** null in peace. activeId is null while nobody that the players see acts. */
  fight: { round: number; activeId: string | null; order: string[] } | null;
}

/** What the game master shows on the map for a moment. */
export interface MapMarks {
  measure: MapMeasure | null;
  pointer: { x: number; y: number } | null;
}

export interface MapMeasure {
  kind: 'ruler' | 'circle' | 'cone' | 'line';
  /** The start, or the middle of a circle. */
  from: { x: number; y: number };
  to: { x: number; y: number };
}

export interface ShownRoom {
  id: string;
  name: string;
  x: number;
  y: number;
  width: number;
  height: number;
}

export interface ShownToken {
  id: string;
  name: string;
  x: number;
  y: number;
  player: boolean;
  /** Address of its picture. */
  image: string | null;
  states: TokenState[];
}

/** Something that helps or hinders someone for a while. */
export interface TokenState {
  id: string;
  name: string;
  good: boolean;
  /** Made up by the game master. */
  own: boolean;
  /** The rounds that remain, on a token in a fight. */
  left?: number;
  /** What the game master counts with it, on a character. */
  count?: number;
}

/** A table, a lamp, a chest. */
export interface ShownItem {
  id: string;
  name: string;
  x: number;
  y: number;
  width: number;
  height: number;
  /** The cells it takes, once turned: ['##', '#.'] for a corner. */
  shape: string[];
  /** Of its picture, in quarters, clockwise. */
  turns: number;
  image: string | null;
  /** Whether nobody can stand there. */
  blocking: boolean;
}

export interface ShownPicture {
  id: string;
  /** Empty when the players do not know the name. */
  title: string;
  image: string;
  /** Large, in the middle of the screen. One at most. */
  focused: boolean;
}

/** What any screen of the house may know, without an account. */
export interface RoomState {
  version: string;
  language: Language;
  needsGameMaster: boolean;
  /** The table waits for its code, and says nothing else. */
  locked: boolean;
  /** The campaign being played, an empty text without a campaign, null when the table is free. */
  playing: string | null;
  screen: ScreenMode;
  scene: { title: string; image: string | null } | null;
  /** Only what the game master has revealed. null unless the screen shows the map. */
  map: ShownMap | null;
  /** Cards laid on the scene or on the map, the oldest first. */
  pictures: ShownPicture[];
  /** null unless one is meant for the players. */
  timer: TimerState | null;
  /** Only those meant for the players. */
  counters: { id: string; name: string; value: number }[];
  joinAddress: string;
  present: string[];
  /** The latest first. */
  rolls: PublicRoll[];
  /** null when the table plays something else. */
  yams: YamsState | null;
  poker: PokerState | null;
  belote: BeloteState | null;
  tarot: TarotState | null;
  horses: HorseState | null;
  /** A game of another application. */
  extra: ExtraState | null;
}
