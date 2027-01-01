export type Category = 'music' | 'ambience' | 'effect';

export interface Sound {
  id: string;
  name: string;
  group: string | null;
  category: Category;
  volume: number;
  favorite: boolean;
  variants: number;
}

export interface Scene {
  id: string;
  name: string;
  /** null: a scene that fits anywhere. */
  scenario: string | null;
  music: { mode: 'keep' | 'silence' | 'play'; soundId: string | null; volume: number };
  ambiences: { soundId: string; volume: number }[];
  effects: string[];
  /** Comes from a campaign: it is modified in the workshop, not here. */
  locked: boolean;
}

export type LightMovement = 'fixed' | 'candle' | 'flames' | 'storm' | 'breathing' | 'water';

export type LightRole = 'ambiance';

/** segment: null for the whole lamp. */
export interface LampUse {
  segment: number | null;
  role: LightRole;
}

export interface Lamp {
  id: string;
  name: string;
  address: string;
  reachable: boolean;
  uses: LampUse[];
  segments: { id: number; name: string; start: number; stop: number }[];
}

export interface LightsState {
  lamps: Lamp[];
  /** The one of the scene, or null when no scene has changed it. */
  light: { color: string; color2: string | null; color3: string | null; power: number; movement: LightMovement } | null;
  /** False when the game master has switched the lamps off. */
  on: boolean;
  brightness: number;
}

/** A lamp of the house that the table does not use. */
export interface FoundLamp {
  name: string;
  address: string;
}

export interface Volumes {
  master: number;
  music: number;
  ambience: number;
  effects: number;
  voices: number;
}

export interface AppState {
  sceneId: string | null;
  /** The last scene played from a scenario, to come back to after a general one. */
  storySceneId: string | null;
  music: { soundId: string; paused: boolean; position: number; duration: number } | null;
  loopMusic: boolean;
  ambiences: string[];
  effects: string[];
  /** Id of the sound of a character, or of the team, being heard. */
  voice: string | null;
  volumes: Volumes;
  output: { selected: string | null; active: string | null; available: string[] };
}
