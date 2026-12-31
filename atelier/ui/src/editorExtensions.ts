import { Mention } from '@tiptap/extension-mention';
import { Paragraph } from '@tiptap/extension-paragraph';
import { Markdown } from '@tiptap/markdown';
import { StarterKit } from '@tiptap/starter-kit';
import { MENTION, readMentionName, writeMention } from './text';

const mentionAtStart = new RegExp(`^${MENTION.source}`);

/** A link to an entry, stored as an ordinary Markdown link so that the text stays readable anywhere. */
export const EntryMention = Mention.extend({
  markdownTokenName: 'mention',
  markdownTokenizer: {
    name: 'mention',
    level: 'inline',
    start: (source: string) => source.search(MENTION),
    tokenize: (source: string) => {
      const match = mentionAtStart.exec(source);
      return match ? { type: 'mention', raw: match[0], label: readMentionName(match[1]), id: match[2] } : undefined;
    },
  },
  parseMarkdown: (token) => ({ type: 'mention', attrs: { id: token.id, label: token.label } }),
  renderMarkdown: (node) => writeMention(String(node.attrs?.id), String(node.attrs?.label ?? '')),
});

/** What would start a title, a list, a quote or a line when the text is read again. */
const blockMarker = /^( {0,3})(?:(#{1,6}|[-+])(?=\s|$)|(\d{1,9})([.)])(?=\s|$)|(>|-(?=[-\s]*-[-\s]*$)|=(?==*\s*$)))/gm;

const escapeBlockMarkers = (markdown: string) =>
  markdown.replace(blockMarker, (_, indent: string, mark?: string, digits?: string, stop?: string, other?: string) =>
    digits ? `${indent}${digits}\\${stop}` : `${indent}\\${mark ?? other}`,
  );

/** The library escapes bold or links, but not the markers that only count at the start of a line. */
const SafeParagraph = Paragraph.extend({
  renderMarkdown(node, helpers, context) {
    return escapeBlockMarkers(this.parent?.(node, helpers, context) ?? '');
  },
});

/** Only what Markdown can store: anything else would vanish at the next opening. */
export const textExtensions = [
  StarterKit.configure({
    paragraph: false,
    underline: false,
    trailingNode: false,
    heading: { levels: [2, 3] },
    link: { openOnClick: false },
  }),
  SafeParagraph,
  Markdown,
];
