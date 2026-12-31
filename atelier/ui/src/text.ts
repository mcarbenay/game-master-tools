/** Lower case and without accents, to compare what people type. */
export const plain = (text: string) =>
  text
    .normalize('NFD')
    .replace(/\p{Diacritic}/gu, '')
    .toLowerCase();

/** A link to an entry, as stored in the Markdown texts: [@Name](fiche:id). */
export const MENTION = /\[@((?:\\.|[^\]\\])*)\]\(fiche:([\w-]+)\)/;

export const writeMention = (id: string, name: string) => `[@${name.replace(/[[\]\\]/g, '\\$&')}](fiche:${id})`;

export const readMentionName = (escaped: string) => escaped.replace(/\\(.)/g, '$1');

const mentions = new RegExp(MENTION, 'g');

export const mentionedIds = (markdown: string) => new Set([...markdown.matchAll(mentions)].map((match) => match[2]));

/** What a search looks at: the names of the linked entries, not their identifiers. */
export const searchable = (markdown: string) =>
  plain(markdown.replace(mentions, (_, name: string) => readMentionName(name)).replace(/\\(.)/g, '$1'));

export const count = (total: number, noun: string) => `${total} ${noun}${total > 1 ? 's' : ''}`;

const inUnits = new Intl.NumberFormat('fr', { maximumSignificantDigits: 2 });

export const fileSize = (bytes: number) =>
  bytes < 1e6 ? 'moins de 1 Mo' : bytes < 1e9 ? `${inUnits.format(bytes / 1e6)} Mo` : `${inUnits.format(bytes / 1e9)} Go`;
