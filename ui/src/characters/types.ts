import type { TokenState } from '../people/types';
import type { Media, PlayerRef } from '../teams/types';

/** Same in every language, or one text for each. */
export type LocalText = string | { fr: string; en: string };

/** The rules of the game being played. See SystemPack.cs in the workshop for what each part means. */
export interface SystemPack {
  name: LocalText;
  traits: TraitGroup[];
  gauges: Gauge[];
  dice: Record<string, DiceMethod>;
  rolls: Roll[];
  lists?: EntryList[] | null;
}

/** A part of the sheet where lines are added as needed. */
export interface EntryList {
  id: string;
  name: LocalText;
  fields?: EntryField[] | null;
}

export interface EntryField {
  id: string;
  name: LocalText;
  type: 'text' | 'number' | 'trait';
  max?: number | null;
  /** The groups where a trait is picked. */
  from?: string[] | null;
}

/** values: by field. A trait is its id. */
export interface SheetEntry {
  id: string;
  name: string;
  values: Record<string, string>;
}

/** Lines of a list that matter to the rolls made with a trait. trait and value: names of fields. */
export interface EntrySource {
  list: string;
  trait: string;
  value?: string | null;
}

/** A kind of character: the mages, their companions… */
export interface CharacterGroup {
  id: string;
  name: LocalText;
}

export interface TraitGroup {
  id: string;
  name: LocalText;
  min: number;
  max: number;
  traits: { id: string; name: LocalText }[];
}

export interface Gauge {
  id: string;
  name: LocalText;
  type: 'points' | 'levels' | 'wounds' | 'boxes';
  levels: { name: LocalText; penalty: number }[] | null;
  /** A ticked box puts the rolls at a disadvantage. */
  hinders?: boolean;
}

export interface DiceMethod {
  name: LocalText;
  method: 'sum' | 'under' | 'pool';
  botchOn: number | null;
  levels: { name: LocalText }[] | null;
  bonusDice: number;
  explodeOn: number | null;
  /** 0 when the game has neither advantages nor disadvantages. */
  advantage?: number;
  risk?: RiskDice | null;
  /** The gauge that loses a point to throw all the dice again. */
  rerollWith?: string | null;
}

/** Dice of a pool that the player may swap for others, which bring more hits, and trouble. */
export interface RiskDice {
  hits: number;
  complicationOn: number;
  maxReduction: number;
  /** dice: how many, for each reduction of the risk. Past the end, all of them. */
  levels: { name: LocalText; dice: number[] }[];
  /** Rank of the usual level. */
  start: number;
  reductionFrom?: EntrySource | null;
}

export interface Roll {
  id: string;
  name: LocalText;
  dice: string;
  /** Each part: an id, or groups where the player picks. */
  add: (string | string[])[];
  limit: string | null;
  /** Claimed by the player or not. It replaces the free bonus. */
  bonus?: { name: LocalText; value: number; from?: EntrySource | null } | null;
}

export interface GaugeState {
  /** The points, the rank of the level, or the boxes ticked. */
  value: number;
  max: number | null;
  /** How many wounds of each level. */
  counts: number[] | null;
}

export interface CharacterSheet {
  id: string;
  name: string;
  role: string;
  players: PlayerRef[];
  traits: Record<string, number>;
  gauges: Record<string, GaugeState>;
  penalty: number;
  ask: AskedRoll | null;
  medias: Media[];
  lists: Record<string, SheetEntry[]>;
  /** What helps or hinders them, until the game master takes it away. */
  states: TokenState[];
}

/** The roll that the game master waits for. */
export interface AskedRoll {
  rollId: string;
  name: string;
  /** Only when the player needs it to choose their risk. */
  difficulty?: number | null;
}

export interface OwnMedias {
  id: string;
  name: string;
  /** Name of the team. */
  team: string;
  medias: Media[];
}

export interface SheetState {
  /** Address of the pack, or null when the campaign has none. */
  system: string | null;
  /** The character being played. */
  sheet: CharacterSheet | null;
  /** All those of this player. */
  characters: { id: string; name: string; ask: AskedRoll | null }[];
  /** Name of the team that is playing. */
  team: string | null;
  /** Changes with the journal. */
  journal: number;
  teamMedias: Media[];
  /** wait: seconds before the next sound. */
  voices: { muted: boolean; wait: number };
  /** Every character of this player, in every team, even when nobody plays. */
  mine: OwnMedias[];
}

/** A die as it fell. tone: good for a hit, bad for what may hurt. */
export interface Die {
  face: number;
  tone: RollTone;
  /** One of the risk dice. */
  risk?: boolean;
}

/** A die that rolls on the shared screen. */
export interface ThrownDie {
  /** 100 for the one that gives the tens. */
  sides: number;
  face: number;
  tone: RollTone;
  /** 0 for the first throw. Each of the others was called for by the one before. */
  wave: number;
  /** One of the risk dice. */
  risk?: boolean;
}

export type RollTone = 'neutral' | 'good' | 'bad' | 'disaster';

export interface JournalEntry {
  id: string;
  who: string;
  roll: string;
  reading: { total: string; verdict: string; tone: RollTone; note: string; dice?: Die[] | null; expected?: string | null; expectedHidden?: boolean };
  secret: boolean;
}

/** For the game master alone. */
export interface CharactersState {
  system: string | null;
  /** Those in play. The others wait in the team. */
  sheets: CharacterSheet[];
  /** The last rolls. */
  journal: JournalEntry[];
  teamId: string | null;
  playedScenes: string[];
  /** Changes with the whole journal. */
  journalVersion: number;
  teamMedias: Media[];
  /** The sounds of the players. cooldown: in seconds. mutedPlayers: person ids. */
  voices: { cooldown: number; muted: boolean; mutedPlayers: string[] };
}

/** What everyone may see of a roll. */
export interface PublicRoll {
  id: string;
  who: string;
  roll: string;
  total: string;
  verdict: string;
  tone: RollTone;
  dice?: Die[] | null;
  expected?: string | null;
  /** null when nobody typed each die. */
  thrown?: ThrownDie[] | null;
  /** In seconds, when this was received. */
  age: number;
}

export interface RollRequest {
  rollId: string;
  picks: string[];
  limit: string | null;
  options: { bonus: number; botchDice: number; bonusDice: number; allOut: boolean } & RiskOptions;
  /** Read on real dice so far, or null for the dice of the application. */
  typed: number[] | null;
  /** Throws all the dice of the last roll again, against a point. */
  again: boolean;
}

/** advantage: 1, or -1 for a disadvantage. risk: how many dice. reduction: how many complications are ignored. */
export interface RiskOptions {
  advantage: number;
  risk: number;
  reduction: number;
}

export interface RollAnswer {
  entry: JournalEntry | null;
  next: { text: string; min: number; max: number; die: number | null } | null;
}
