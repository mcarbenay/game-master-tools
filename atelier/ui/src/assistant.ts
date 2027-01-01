import { send } from './api';
import { MENTION, readMentionName } from './text';
import { t } from './i18n';

/** An application that was let in. */
export interface Access {
  id: string;
  name: string;
  createdAt: string;
  lastUsedAt: string;
}

export interface AssistantState {
  /** Null while the port is closed. */
  address: string | null;
  path: string;
  accesses: Access[];
}

type Values = Record<string, string | boolean | string[] | null>;

export interface Change {
  id: string;
  at: string;
  by: string;
  kind: 'campaign' | 'lore' | 'session' | 'scene';
  documentId: string;
  name: string;
  created: boolean;
  undoneAt: string | null;
  /** Only the fields that changed. Empty for a new document. */
  before: Values;
  after: Values;
}

export const assistant = {
  read: () => send<AssistantState>('GET', '/api/assistant'),
  setAddress: (address: string) => send('PUT', '/api/assistant/address', { address }),
  newCode: () => send<{ code: string; expiresAt: string }>('POST', '/api/assistant/code'),
  close: (id: string) => send('DELETE', `/api/assistant/accesses/${id}`),
  changes: (campaignId: string) => send<Change[]>('GET', `/api/campaigns/${campaignId}/assistant-changes`),
  undo: (campaignId: string, id: string) => send('PUT', `/api/campaigns/${campaignId}/assistant-changes/${id}/undo`),
};

const SERIES_GAP = 30 * 60 * 1000;

/** Changes made in one go, so that they can be undone together. They come the latest first, and stay so. */
export function seriesOf(changes: Change[]): Change[][] {
  const series: Change[][] = [];
  for (const change of changes) {
    const previous = series.at(-1)?.at(-1);
    if (previous && previous.by === change.by && Date.parse(previous.at) - Date.parse(change.at) < SERIES_GAP) series.at(-1)!.push(change);
    else series.push([change]);
  }
  return series;
}

/** As the sheets call them, in their order. */
const FIELDS: [string, string][] = [
  ['name', t`Nom`],
  ['type', t`Type`],
  ['shape', t`Déroulement`],
  ['text', t`Texte`],
  ['acting', t`Comment le jouer`],
  ['rolls', t`Jets utiles`],
  ['truth', t`Ce qui se passe vraiment`],
  ['knownToPlayers', t`Ce que les joueurs savent`],
  ['intention', t`Intention`],
  ['reminders', t`À ne pas oublier`],
  ['loreIds', t`Fiches utiles ici`],
  ['nextIds', t`De là, les joueurs peuvent aller à`],
];

/** The names of the code, as the server keeps them. */
const WORDS: Record<string, string> = {
  Place: t`Lieu`,
  Npc: t`PNJ`,
  Group: t`Groupe`,
  Secret: t`Secret`,
  Thread: t`Un fil : les scènes se suivent`,
  Map: t`Un plan : les joueurs choisissent`,
};

const mentions = new RegExp(MENTION, 'g');

function textOf(field: string, value: Values[string] | undefined, nameOf: (id: string) => string) {
  if (typeof value === 'boolean') return value ? t`Connu des joueurs` : t`Inconnu des joueurs`;
  if (Array.isArray(value)) return value.map(nameOf).join(', ');
  if (field === 'type' || field === 'shape') return WORDS[value ?? ''] ?? '';
  return (value ?? '').replace(mentions, (_, name: string) => `@${readMentionName(name)}`);
}

/** What changed, field by field. A new document only shows what it holds. */
export const fieldsOf = (change: Change, nameOf: (id: string) => string) =>
  FIELDS.filter(([field]) => field in change.after)
    .map(([field, label]) => ({
      field,
      label,
      before: textOf(field, change.before[field], nameOf),
      after: textOf(field, change.after[field], nameOf),
    }))
    .filter(({ field, before, after }) => (change.created ? after !== '' && field !== 'name' && change.after[field] !== false : before !== after));
