import type { LocalText } from '../characters/types';
import type { TeamSummary } from '../teams/types';
import type { ShownMap, ShownRoom, ShownToken } from '../people/types';
import { say } from '../characters/useSystem';
import { t } from '../i18n';

export interface TableStatus {
  /** null: nothing is being played. A null campaign plays the sounds of the table alone. */
  active: { campaignId: string | null; sessionId: string | null; teamId: string | null; boardGame: string | null } | null;
  campaigns: InstalledCampaign[];
  installing: { name: string | null; received: number; unpacking: boolean } | null;
  workshop: string | null;
  teams: TeamSummary[];
}

export interface InstalledCampaign {
  id: string;
  name: string;
  game: string;
  exportedAt: string;
  sessions: { id: string; name: string }[];
  /** Name of its game system. */
  system: LocalText | null;
  systemVersion: number | null;
  /** Address of its picture. */
  cover: string | null;
}

/** The maps of the campaign being played, with everything the players must not know. */
export interface MapsState {
  maps: { id: string; name: string }[];
  /** The map on the table. */
  open: OpenMap | null;
}

export interface OpenMap {
  id: string;
  name: string;
  columns: number;
  rows: number;
  image: string | null;
  rooms: (ShownRoom & { visible: boolean })[];
  tokens: (ShownToken & { visible: boolean })[];
  players: ShownMap;
}

/** What was written in the workshop. The texts are in Markdown. */
export interface CampaignTexts {
  session: SessionTexts | null;
  /** Those of the session, then the generic steps. */
  scenes: SceneTexts[];
  lore: LoreEntry[];
}

export interface SessionTexts {
  id: string;
  name: string;
  truth: string;
  knownToPlayers: string;
  intention: string;
}

export interface SceneTexts {
  id: string;
  name: string;
  sessionId: string | null;
  text: string;
  /** One per line. */
  reminders: string;
  loreIds: string[] | null;
  mapId: string | null;
}

export interface LoreEntry {
  id: string;
  type: 'pnj' | 'lieu' | 'groupe' | 'secret';
  name: string;
  text: string;
  knownToPlayers: boolean;
  acting: string;
  /** One per line. */
  rolls: string;
  imageIds: string[] | null;
}

/** An older workshop says nothing more than the name and the game. */
export interface WorkshopCampaign {
  id: string;
  name: string;
  game: string;
  system: LocalText | null;
  systemVersion: number | null;
  sessions: number | null;
  changedAt: string | null;
  coverId: string | null;
}

export interface InstallResult {
  id: string;
  name: string;
  missing: number;
}

const games: Record<string, string> = {
  'ars-magica': 'Ars Magica',
  cthulhu: t`L'Appel de Cthulhu`,
  shadowrun: 'Shadowrun',
};

export const gameName = (game: string, system?: LocalText | null) => (system ? say(system) : (games[game] ?? t`Autre jeu`));

/** An address, as people write it. */
export const bare = (address: string) => address.replace(/^http:\/\/|\/$/g, '');

/** The same picture, for a list. */
export const smallCover = (address: string | null) => address && `${address}&small=true`;

export interface TimerState {
  /** Seconds it was given. */
  total: number;
  /** Seconds, negative once the time is up. */
  left: number;
  running: boolean;
  /** Whether the players see it. */
  shown: boolean;
  /** When this device learnt it, by its own clock. */
  at: number;
}

export interface Counter {
  id: string;
  name: string;
  value: number;
  shown: boolean;
}

export interface ToolsState {
  timer: TimerState | null;
  /** null when no team plays: there is nowhere to keep them. */
  counters: Counter[] | null;
}
