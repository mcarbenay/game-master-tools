/** The games of other applications, for the game master. */
export interface ExtrasState {
  packages: ExtraPackage[];
  /** Of a game server being written on another machine. */
  address: string | null;
}

export interface ExtraPackage {
  id: string;
  name: string;
  version: string | null;
  /** It runs at the address above, not on the table. */
  remote: boolean;
  games: ExtraGame[];
}

export interface ExtraGame {
  id: string;
  name: string;
  minPlayers: number;
  maxPlayers: number;
  note: string | null;
  /** Addresses, for the game master only. */
  thumbnail: string | null;
  image: string | null;
  /** In Markdown. */
  description: string | null;
  minAge: number | null;
  category: string | null;
  options: { id: string; name: string; start: string; choices: { value: string; name: string }[] }[];
  /** Only received once the code of the private content is given. */
  private: boolean;
}

/** What every screen may know of the match. What is said of the game itself is only known to its page. */
export interface ExtraState {
  id: string;
  title: string;
  page: string;
  players: { id: string; name: string }[];
  step: number;
  table: unknown;
  finished: boolean;
}

/** What the holder of this device alone may see, to show with the state of the same step. */
export interface ExtraView {
  id: string;
  step: number;
  view: unknown;
}
