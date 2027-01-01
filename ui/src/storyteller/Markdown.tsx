import { Marked, type Token, type Tokens } from 'marked';
import { createElement, type ReactNode } from 'react';
import type { LoreEntry } from '../table/types';
import { nextMention, readMention } from './mentions';

interface MentionToken extends Tokens.Generic {
  type: 'mention';
  name: string;
  id: string;
}

const marked = new Marked({
  extensions: [
    {
      name: 'mention',
      level: 'inline',
      start: nextMention,
      tokenizer: (source) => {
        const mention = readMention(source);
        return mention ? { type: 'mention', ...mention } : undefined;
      },
    },
  ],
});

const entities: Record<string, string> = { amp: '&', lt: '<', gt: '>', quot: '"', nbsp: '\u00a0' };

/** The workshop writes these few characters by their names. */
const decode = (text: string) => text.replace(/&(amp|lt|gt|quot|nbsp);/g, (_, name: string) => entities[name]);

interface Props {
  text: string;
  lore: Map<string, LoreEntry>;
  onEntry: (id: string) => void;
}

/** Builds elements from what was understood. HTML found in an imported text is shown as it is written. */
export function Markdown({ text, lore, onEntry }: Props) {
  const children = (tokens: Token[] | undefined): ReactNode[] => (tokens ?? []).map(show);

  const show = (token: Token, key: number): ReactNode => {
    switch (token.type) {
      case 'space':
      case 'def':
        return null;
      case 'mention': {
        const { id, name } = token as MentionToken;
        const entry = lore.get(id);
        return entry ? (
          <button key={key} type="button" className="vg-chip" onClick={() => onEntry(id)}>
            {entry.name}
          </button>
        ) : (
          <span key={key} className="vg-chip is-missing">
            {name}
          </span>
        );
      }
      case 'heading':
        return createElement(token.depth <= 2 ? 'h4' : 'h5', { key }, children(token.tokens));
      case 'paragraph':
        return <p key={key}>{children(token.tokens)}</p>;
      case 'blockquote':
        return <blockquote key={key}>{children(token.tokens)}</blockquote>;
      case 'list': {
        const { ordered, start, items } = token as Tokens.List;
        const content = items.map((item, index) => <li key={index}>{children(item.tokens)}</li>);
        return ordered ? (
          <ol key={key} start={start || 1}>
            {content}
          </ol>
        ) : (
          <ul key={key}>{content}</ul>
        );
      }
      case 'hr':
        return <hr key={key} />;
      case 'br':
        return <br key={key} />;
      case 'strong':
        return <strong key={key}>{children(token.tokens)}</strong>;
      case 'em':
        return <em key={key}>{children(token.tokens)}</em>;
      case 'del':
        return <del key={key}>{children(token.tokens)}</del>;
      case 'code':
        return <pre key={key}>{token.text}</pre>;
      case 'link':
        // The table may have no Internet, and leaving the page during a game would be a trap.
        return <span key={key}>{children(token.tokens)}</span>;
      default:
        return 'tokens' in token && token.tokens ? (
          <span key={key}>{children(token.tokens)}</span>
        ) : (
          decode('text' in token ? String(token.text) : token.raw)
        );
    }
  };

  return <div className="prose">{children(marked.lexer(text))}</div>;
}
