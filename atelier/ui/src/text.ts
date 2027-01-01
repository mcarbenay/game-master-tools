import { locale, t } from './i18n';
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

/** The beginning of a text, without its headings and formatting, for a card. */
export function excerpt(markdown: string, length = 180) {
  const text = markdown
    .replace(mentions, (_, name: string) => readMentionName(name))
    .replace(/!?\[([^\]]*)\]\([^)]*\)/g, '$1')
    .replace(/^\s*#{1,6}\s.*$/gm, '')
    .replace(/^\s*(>|[-+*]|\d+\.)\s+/gm, '')
    .replace(/\\(.)|\*\*|__|~~|`|(?<!\w)[*_]|[*_](?!\w)/g, (_, escaped?: string) => escaped ?? '')
    .replace(/\s+/g, ' ')
    .trim();
  return text.length <= length ? text : `${text.slice(0, text.lastIndexOf(' ', length) + 1 || length).trimEnd()}…`;
}

const inUnits = new Intl.NumberFormat(locale, { maximumSignificantDigits: 2 });

export const fileSize = (bytes: number) =>
  bytes < 1e6 ? t`moins de 1 Mo` : bytes < 1e9 ? t`${inUnits.format(bytes / 1e6)} Mo` : t`${inUnits.format(bytes / 1e9)} Go`;
