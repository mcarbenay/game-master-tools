import type { Language } from '../i18n';

export interface Person {
  id: string;
  name: string;
  gameMaster: boolean;
}

export type ScreenMode = 'scene' | 'join' | 'black';

/** What any screen of the house may know, without an account. */
export interface RoomState {
  version: string;
  language: Language;
  needsGameMaster: boolean;
  /** The campaign being played, an empty text without a campaign, null when the table is free. */
  playing: string | null;
  screen: ScreenMode;
  scene: { title: string; image: string | null } | null;
  joinAddress: string;
  present: string[];
}
