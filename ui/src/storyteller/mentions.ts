/** A link to an entry, as the workshop writes it: [@Name](fiche:id). */
const MENTION = /\[@((?:\\.|[^\]\\])*)\]\(fiche:([\w-]+)\)/;

const everywhere = new RegExp(MENTION, 'g');
const atStart = new RegExp(`^${MENTION.source}`);

const unescape = (name: string) => name.replace(/\\(.)/g, '$1');

export const mentionedIds = (markdown: string) => [...markdown.matchAll(everywhere)].map((match) => match[2]);

/** What a search looks at: the names of the linked entries, not their identifiers. */
export const readable = (markdown: string) => unescape(markdown.replace(everywhere, '$1'));

export const nextMention = (markdown: string) => markdown.search(MENTION);

export function readMention(markdown: string) {
  const match = atStart.exec(markdown);
  return match && { raw: match[0], name: unescape(match[1]), id: match[2] };
}
