import { Editor } from '@tiptap/core';
import { afterEach, expect, test } from 'vitest';
import { EntryMention, textExtensions } from './editorExtensions';
import { mentionedIds, searchable } from './text';

const opened: Editor[] = [];

const open = (content: string) => {
  const editor = new Editor({ extensions: [...textExtensions, EntryMention], content, contentType: 'markdown' });
  opened.push(editor);
  return editor;
};

// An editor left open still has a timer running, which fails once the page is gone.
afterEach(() => opened.splice(0).forEach((editor) => editor.destroy()));

test.each([
  'Trente maisons, une église trop grande.\n\nLa cloche ne sonne plus.',
  '## Le soir\n\n- **Berthe** a peur\n- Le moine *boit*\n\n1. un\n2. deux',
  '> Une rumeur\n\nVoir [@Le curé Anselme](fiche:0192-ab), puis [le plan](https://exemple.fr).',
  'L’[@Auberge \\[du pont\\]](fiche:a1) est fermée.',
])('gives back the same Markdown: %s', (markdown) => {
  expect(open(markdown).getMarkdown().trim()).toBe(markdown);
});

test.each(['2 * 3 * 4', '# pas un titre', '- pas une liste', '1. pas une liste', '<b>gras</b> & co', 'a_b_c [x](y)', '> non', '`non`', '~~non~~', '---', '&eacute;', '+ non', '1) non', '===', '-', '#', '>non', '-3 au jet', '2026. ', 'C:\\temp\\*'])(
  'keeps typed characters as they are: %s',
  (typed) => {
    const editor = open('');
    editor.commands.insertContent({ type: 'text', text: typed });
    const reopened = open(editor.getMarkdown());
    expect(reopened.getText()).toBe(typed);
    expect(reopened.state.doc.firstChild?.type.name).toBe('paragraph');
  },
);

test('reads the linked entries of a text', () => {
  const markdown = 'De [@Berthe](fiche:b1) à [@Odon \\[le vieux\\]](fiche:o-2), pas [ici](https://exemple.fr).';
  expect([...mentionedIds(markdown)]).toEqual(['b1', 'o-2']);
  expect(searchable(markdown)).toContain('odon [le vieux]');
  expect(searchable(markdown)).not.toContain('o-2');
});
