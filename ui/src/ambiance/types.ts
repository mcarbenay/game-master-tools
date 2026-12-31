export type Category = 'music' | 'ambience' | 'effect';

export interface Sound {
  id: string;
  name: string;
  group: string | null;
  category: Category;
  volume: number;
}

export interface Volumes {
  master: number;
  music: number;
  ambience: number;
  effects: number;
}

export interface AppState {
  music: { soundId: string; paused: boolean; position: number; duration: number } | null;
  loopMusic: boolean;
  ambiences: string[];
  effects: string[];
  volumes: Volumes;
  output: { selected: string | null; active: string | null; available: string[] };
}
