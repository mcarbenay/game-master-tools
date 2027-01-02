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
  /** What a character may be, such as an elf. Without a choice, the first one. */
  kinds?: { name: LocalText; options: Kind[] } | null;
  /** Points that the whole team shares. standsFor: the gauge that they may replace. */
  teamGauges?: { id: string; name: LocalText; standsFor?: string | null }[] | null;
  damage?: DamageType[] | null;
}

/** A number, or a calculation that only the server makes. */
export type Formula = number | string;

/** max: by trait, when it is not that of the group. */
export interface Kind {
  id: string;
  name: LocalText;
  max?: Record<string, number> | null;
}

/** wounds: from the lightest, each one a gauge. gives: what it does instead, whatever it reaches. */
export interface DamageType {
  id: string;
  name: LocalText;
  wounds?: { gauge: string; over: number }[] | null;
  gives?: Record<string, Formula> | null;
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
  type: 'text' | 'number' | 'trait' | 'boxes';
  max?: number | null;
  /** The groups where a trait is picked. */
  from?: string[] | null;
  /** Fields of the line, added up: these boxes are ticked by any damage above. */
  over?: string[] | null;
}

/** values: by field. A trait is its id. */
export interface SheetEntry {
  id: string;
  name: string;
  values: Record<string, string>;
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
  /** start: a calculation for those that follow the others. What the player changes is then added. */
  traits: { id: string; name: LocalText; start?: Formula | null }[];
}

export interface Gauge {
  id: string;
  name: LocalText;
  type: 'points' | 'levels' | 'wounds' | 'boxes';
  levels: { name: LocalText; penalty: number }[] | null;
  /** What to tell when a box was just ticked, until the player says that it is over. */
  fresh?: LocalText | null;
  /** null for points without a maximum. */
  max?: Formula | null;
  /** The most that a character may have as their own maximum. */
  limit?: number | null;
  /** The trait without which it is hidden. */
  for?: string | null;
}

/** What the screens need of it. The server does the rest. */
export interface DiceMethod {
  name: LocalText;
  /** usual: proposed to the game master. */
  score?: { name: LocalText; usual?: number; signed?: boolean } | null;
  /** What the game master may ask for, or null. */
  difficulty?: { name: LocalText; start?: number; levels?: { name: LocalText; value: number }[] | null } | null;
  choices?: Choice[] | null;
  /** The gauge that pays to throw all the dice again. */
  rethrow?: { with: string; cost?: number } | null;
}

/** What the player decides before the throw. */
export interface Choice {
  id: string;
  name: LocalText;
  type: 'check' | 'number' | 'pick';
  options?: { name: LocalText }[] | null;
}

/** By choice. options: ranks. lines: ids of the lines of the sheet that help. */
export interface Chosen {
  values: Record<string, number>;
  options: Record<string, number>;
  lines: Record<string, string[]>;
}

/** What the server makes of the choices, before the throw. */
export interface Prepared {
  score: number;
  /** null when nothing was asked, or when it is hidden. */
  difficulty: number | null;
  /** What changes this roll, in words. */
  rules: string[];
  choices: PreparedChoice[];
}

/** options: what each one is worth now. option: rank of the one in use. */
export interface PreparedChoice {
  id: string;
  value: number;
  min: number;
  max: number;
  options: number[];
  option: number | null;
  lines: PreparedLine[];
}

/** value: what ticking it adds, or null for a simple reminder. only: when it applies. detail: what it does. */
export interface PreparedLine {
  id: string;
  name: string;
  value: number | null;
  ticked: boolean;
  only: string;
  detail: string;
}

export interface Roll {
  id: string;
  name: LocalText;
  dice: string;
  /** Each part: an id, or groups where the player picks. */
  add: (string | string[])[];
  limit: string | null;
}

export interface GaugeState {
  /** The points, the rank of the level, or the boxes ticked. */
  value: number;
  max: number | null;
  /** How many wounds of each level. */
  counts: number[] | null;
  /** A box was just ticked, and still hinders. */
  fresh?: boolean;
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
  kind?: string | null;
  /** What resists each kind of damage. */
  resists: Record<string, number>;
  /** Rules that touch no roll, but are good to know. */
  reminders: string[];
}

/** The roll that the game master waits for. */
export interface AskedRoll {
  rollId: string;
  name: string;
  /** Only when the player needs it to choose. */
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
  /** What the team shares, by gauge. */
  teamGauges: Record<string, number>;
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
  /** What the team shares, by gauge. */
  teamGauges: Record<string, number>;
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
  chosen: Chosen;
  /** Read on real dice so far, or null for the dice of the application. */
  typed: number[] | null;
  /** Throws all the dice of the last roll again, against a point. */
  again: boolean;
  /** The gauge that pays to throw them again. */
  price: string | null;
}

export interface RollAnswer {
  entry: JournalEntry | null;
  next: { text: string; min: number; max: number; die: number | null } | null;
}
