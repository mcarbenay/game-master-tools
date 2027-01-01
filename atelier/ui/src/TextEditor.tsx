import { EditorContent, useEditor, useEditorState, type Editor } from '@tiptap/react';
import type { SuggestionKeyDownProps, SuggestionProps } from '@tiptap/suggestion';
import { Placeholder } from '@tiptap/extensions';
import { useEffect, useId, useRef, useState } from 'react';
import type { LoreEntry } from './api';
import { EntryMention, textExtensions } from './editorExtensions';
import { LORE_TYPES } from './labels';
import { plain } from './text';
import { locale, t } from './i18n';

interface Props {
  label: string;
  /** Markdown, read once: give the component another key to load another text. */
  initialText: string;
  /** The entries that can be linked. */
  lore: LoreEntry[];
  onChange: (markdown: string) => void;
  onOpen: (entryId: string) => void;
}

interface Choice {
  id: string;
  label: string;
}

const MAX_CHOICES = 8;

export function TextEditor({ label, initialText, lore, onChange, onOpen }: Props) {
  const labelId = useId();
  const listId = useId();
  // The editor is created once; it reaches the current values through this.
  const current = useRef({ lore, onChange, onOpen });
  useEffect(() => {
    current.current = { lore, onChange, onOpen };
  });

  const [suggestion, setSuggestion] = useState<SuggestionProps<LoreEntry, Choice> | null>(null);
  const [active, setActive] = useState(0);
  const onKey = useRef<(event: KeyboardEvent) => boolean>(() => false);

  const choices = suggestion?.items ?? [];
  const choose = (entry: LoreEntry) => suggestion?.command({ id: entry.id, label: entry.name });
  useEffect(() => {
    onKey.current = (event) => {
      if (choices.length === 0) return false;
      if (event.key === 'ArrowDown') setActive((active + 1) % choices.length);
      else if (event.key === 'ArrowUp') setActive((active + choices.length - 1) % choices.length);
      else if (event.key === 'Enter' || event.key === 'Tab') choose(choices[active]);
      else return false;
      return true;
    };
  });

  const editor = useEditor({
    extensions: [
      ...textExtensions,
      Placeholder.configure({ placeholder: t`Écris ici. Tape @ pour citer une fiche.` }),
      EntryMention.configure({
        deleteTriggerWithBackspace: true,
        renderText: ({ node }) => nameOf(current.current.lore, node.attrs),
        renderHTML: ({ node }) => {
          const exists = current.current.lore.some((entry) => entry.id === node.attrs.id);
          return [
            'span',
            {
              'data-type': 'mention',
              'data-id': node.attrs.id,
              'data-label': node.attrs.label,
              class: exists ? 'mention' : 'mention missing',
              title: exists ? t`Ouvrir la fiche` : t`Cette fiche a été supprimée`,
            },
            nameOf(current.current.lore, node.attrs),
          ];
        },
        suggestion: {
          allowSpaces: true,
          // French puts the link right after an apostrophe: « l’@auberge ».
          allowedPrefixes: null,
          // Without the space that the library adds: a full stop or a comma often follows.
          command: ({ editor, range, props }) =>
            editor.chain().focus().insertContentAt(range, { type: 'mention', attrs: props }).run(),
          items: ({ query }) => findEntries(current.current.lore, query),
          render: () => ({
            onStart: (props) => {
              setActive(0);
              setSuggestion(props);
            },
            onUpdate: (props) => {
              setActive(0);
              setSuggestion(props);
            },
            onKeyDown: ({ event }: SuggestionKeyDownProps) => onKey.current(event),
            onExit: () => setSuggestion(null),
          }),
        },
      }),
    ],
    content: initialText,
    contentType: 'markdown',
    editorProps: {
      attributes: { role: 'textbox', 'aria-multiline': 'true', 'aria-labelledby': labelId },
      handleClickOn: (_view, _position, node) => {
        if (node.type.name !== 'mention') return false;
        const { id } = node.attrs;
        if (current.current.lore.some((entry) => entry.id === id)) current.current.onOpen(id);
        return true;
      },
    },
    onUpdate: ({ editor }) => current.current.onChange(editor.getMarkdown()),
  });

  const place = choices.length > 0 ? suggestion?.clientRect?.() : null;

  return (
    <div className="text-editor">
      <div className="row spread">
        <span id={labelId}>{label}</span>
        <Toolbar editor={editor} />
      </div>
      <EditorContent editor={editor} />
      {place && (
        <ul id={listId} className="choices" role="listbox" aria-label={t`Fiches à citer`} style={placeNear(place)}>
          {choices.map((entry, index) => (
            <li
              key={entry.id}
              role="option"
              aria-selected={index === active}
              onMouseDown={(event) => {
                event.preventDefault();
                choose(entry);
              }}
            >
              {entry.name} <span className="quiet">{LORE_TYPES[entry.type].one}</span>
            </li>
          ))}
        </ul>
      )}
    </div>
  );
}

function Toolbar({ editor }: { editor: Editor }) {
  const on = useEditorState({
    editor,
    selector: ({ editor }) => ({
      bold: editor.isActive('bold'),
      italic: editor.isActive('italic'),
      heading: editor.isActive('heading'),
      bulletList: editor.isActive('bulletList'),
      orderedList: editor.isActive('orderedList'),
      blockquote: editor.isActive('blockquote'),
    }),
  });
  const button = (label: string, pressed: boolean, run: () => void) => (
    <button type="button" aria-pressed={pressed} onMouseDown={(event) => event.preventDefault()} onClick={run}>
      {label}
    </button>
  );
  const chain = () => editor.chain().focus();
  return (
    <div className="toolbar" role="toolbar" aria-label={t`Mise en forme`}>
      {button(t`Gras`, on.bold, () => chain().toggleBold().run())}
      {button(t`Italique`, on.italic, () => chain().toggleItalic().run())}
      {button(t`Titre`, on.heading, () => chain().toggleHeading({ level: 2 }).run())}
      {button(t`Liste`, on.bulletList, () => chain().toggleBulletList().run())}
      {button(t`Numéros`, on.orderedList, () => chain().toggleOrderedList().run())}
      {button(t`Citation`, on.blockquote, () => chain().toggleBlockquote().run())}
    </div>
  );
}

/** The current name, or the one written at the time if the entry is gone. */
const nameOf = (lore: LoreEntry[], link: { id?: string | null; label?: string | null }) =>
  lore.find((entry) => entry.id === link.id)?.name || link.label || t`fiche supprimée`;

function findEntries(lore: LoreEntry[], query: string) {
  const wanted = plain(query).trim();
  const rank = (entry: LoreEntry) => {
    const name = plain(entry.name);
    if (name.startsWith(wanted)) return 0;
    return name.split(/[\s'’-]+/).some((word) => word.startsWith(wanted)) ? 1 : name.includes(wanted) ? 2 : 3;
  };
  return lore
    .map((entry) => ({ entry, rank: rank(entry) }))
    .filter(({ rank }) => rank < 3)
    .sort((a, b) => a.rank - b.rank || a.entry.name.localeCompare(b.entry.name, locale))
    .slice(0, MAX_CHOICES)
    .map(({ entry }) => entry);
}

/** Under the cursor, or above it near the bottom of the window. */
function placeNear(cursor: DOMRect) {
  const left = Math.min(cursor.left, window.innerWidth - 340);
  return cursor.bottom + 320 < window.innerHeight
    ? { left, top: cursor.bottom + 4 }
    : { left, bottom: window.innerHeight - cursor.top + 4 };
}
