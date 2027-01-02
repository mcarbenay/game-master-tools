import type { GameSystem, LocalText, Scene, Session } from './api';
import { HttpError, send } from './api';
import { language, t } from './i18n';

/** A copy of a team, in a list. */
export interface TeamSummary {
  id: string;
  name: string;
  game: string;
  updatedAt: string;
  receivedAt: string;
  characters: string[];
  /** Identifiers of those it has played. */
  campaigns: string[];
}

/** As the table wrote it. */
export interface Team {
  id: string;
  name: string;
  game: string;
  updatedAt: string;
  characters: Character[];
  campaigns: Record<string, { name: string; sessionId?: string | null; lastPlayed?: string | null }>;
  /** The oldest first. */
  journal: JournalLine[];
  /** What the team shares, by gauge. Older tables have none. */
  gauges?: Record<string, number>;
  /** Of the whole team. Older tables have none. */
  medias?: TeamMedia[];
}

/** file: its name in the workshop, made from its content. */
export interface TeamMedia {
  id: string;
  kind: 'image' | 'sound';
  name: string;
  file: string;
}

export interface Character {
  id: string;
  name: string;
  players: { id: string; name: string }[];
  traits: Record<string, number>;
  gauges: Record<string, { value: number; max?: number | null; counts?: number[] | null }>;
  /** One of the kinds of the pack, or nothing for the first one. */
  kind?: string | null;
  /** What was written in each list. Older tables have none. */
  lists?: Record<string, { id: string; name: string; values: Record<string, string> }[]>;
  medias?: TeamMedia[];
  /** Identifier of the chosen picture, otherwise the first one. */
  portrait?: string | null;
}

export interface JournalLine {
  id: string;
  at: string;
  kind: 'game' | 'scene' | 'roll' | 'gauge' | 'note';
  text: string;
  who?: string | null;
  secret?: boolean;
  campaignId?: string | null;
  sessionId?: string | null;
  session?: string | null;
  present?: string[] | null;
  sceneId?: string | null;
  reading?: { total: string; verdict: string; note: string; dice?: { face: number }[] | null; expected?: string | null } | null;
  before?: string | null;
  after?: string | null;
}

/** What the sheets need of a pack. Its texts may be the same in every language. */
export interface Pack {
  traits: { id: string; name: string | LocalText; traits: { id: string; name: string | LocalText }[] }[];
  gauges: {
    id: string;
    name: string | LocalText;
    type: 'points' | 'levels' | 'wounds' | 'boxes';
    /** In words, both are calculations that the server makes. */
    start?: number | string | null;
    max?: number | string | null;
    levels?: { name: string | LocalText }[] | null;
  }[];
  kinds?: { name: string | LocalText; options: { id: string; name: string | LocalText; start?: Record<string, number> | null }[] } | null;
  teamGauges?: { id: string; name: string | LocalText }[] | null;
  lists?: { id: string; name: string | LocalText; fields?: { id: string; name: string | LocalText; type?: string }[] | null }[] | null;
}

export const teams = {
  list: () => send<TeamSummary[]>('GET', '/api/teams'),
  read: async (id: string) => (await send<{ team: Team }>('GET', `/api/teams/${id}`)).team,
  remove: (id: string) => send('DELETE', `/api/teams/${id}`),
  fileAddress: (id: string) => `/api/teams/${id}/file`,
  mediaAddress: (id: string, file: string) => `/api/teams/${id}/files/${file}`,
};

export const portraitOf = ({ medias = [], portrait }: Character) => {
  const pictures = medias.filter((media) => media.kind === 'image');
  return pictures.find((media) => media.id === portrait) ?? pictures[0];
};

/** The pack of a game, or null when this workshop does not have it. */
export async function readPack(game: GameSystem['id']): Promise<Pack | null> {
  try {
    return await send<Pack>('GET', `/api/systems/${encodeURIComponent(game)}/file`);
  } catch (error) {
    if (error instanceof HttpError) return null;
    throw error;
  }
}

export const say = (text: string | LocalText) => (typeof text === 'string' ? text : text[language]);

/** An evening: the line that opens it, null for what was written before any game, and what followed. */
export interface Game {
  start: JournalLine | null;
  lines: JournalLine[];
}

/** Cuts a journal into games, the latest first. Inside each one, the lines stay in order. */
export function gamesOf(journal: JournalLine[]): Game[] {
  const games: Game[] = [];
  for (const line of journal) {
    if (line.kind === 'game') games.push({ start: line, lines: [] });
    else {
      if (games.length === 0) games.push({ start: null, lines: [] });
      games.at(-1)!.lines.push(line);
    }
  }
  return games.reverse();
}

/** When each scene was played for the first time, by scene id. */
export function playedScenes(journal: JournalLine[]) {
  const played = new Map<string, string>();
  for (const { sceneId, at } of journal) if (sceneId && !played.has(sceneId)) played.set(sceneId, at);
  return played;
}

export interface SessionProgress {
  session: Session;
  /** Scenes already played, among all of them. */
  done: number;
  total: number;
  playedAt: string | null;
  /** The one to play now. None when everything has been played. */
  current: boolean;
}

/** Where a team stands in the sessions of a campaign, given in their order. */
export function progressIn(sessions: Session[], scenes: Scene[], played: Map<string, string>): SessionProgress[] {
  const progress = sessions.map((session) => {
    const own = scenes.filter((scene) => scene.sessionId === session.id);
    const dates = own.flatMap((scene) => played.get(scene.id) ?? []).sort();
    return { session, done: dates.length, total: own.length, playedAt: dates[0] ?? null };
  });
  // Players skip scenes, and even sessions: only the last one they have entered counts.
  const last = progress.findLastIndex((one) => one.done > 0);
  const current = last >= 0 && progress[last].done < progress[last].total ? last : last + 1;
  return progress.map((one, index) => ({ ...one, current: index === current }));
}

/** What was written in a line of a list, after its name. */
export function entryText(pack: Pack, list: NonNullable<Pack['lists']>[number], values: Record<string, string>) {
  const traits = pack.traits.flatMap((group) => group.traits);
  return (list.fields ?? [])
    .filter((field) => values[field.id])
    .map((field) => {
      const trait = field.type === 'trait' && traits.find((one) => one.id === values[field.id]);
      return t`${say(field.name)} : ${trait ? say(trait.name) : values[field.id]}`;
    })
    .join(' · ');
}

/** What a character is, such as an elf. Without a choice, the first kind. Nothing when the game has none. */
export const kindOf = (pack: Pack, { kind }: Pick<Character, 'kind'>) =>
  pack.kinds?.options.find((one) => one.id === kind) ?? pack.kinds?.options[0];

/** The state of a gauge in a few words. start: that of the character, when it is not that of the gauge. */
export function gaugeText(gauge: Pack['gauges'][number], state: Character['gauges'][string] | undefined, start = gauge.start) {
  const value = state?.value ?? (Number(start) || 0);
  switch (gauge.type) {
    case 'levels':
      return say(gauge.levels?.[value]?.name ?? '');
    case 'wounds':
      return (
        (gauge.levels ?? [])
          .map((level, index) => ({ name: say(level.name), count: state?.counts?.[index] ?? 0 }))
          .filter((level) => level.count > 0)
          .map((level) => `${level.count} ${level.name}`)
          .join(', ') || '0'
      );
    default:
      return gauge.max && (state?.max || Number(gauge.max)) ? `${value} / ${state?.max ?? gauge.max}` : `${value}`;
  }
}
