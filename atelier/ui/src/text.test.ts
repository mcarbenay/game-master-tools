import { expect, test } from 'vitest';
import { excerpt } from './text';

test('a card shows plain text', () => {
  expect(excerpt('# Titre\n\nLe **bourg** de [@Val\\]noir](fiche:a1), *bien* caché.\n\n- un_mot\n- 3 \\* 2')).toBe(
    'Le bourg de Val]noir, bien caché. un_mot 3 * 2',
  );
});

test('a long text stops between two words', () => {
  expect(excerpt('un deux trois', 9)).toBe('un deux…');
  expect(excerpt('abcdefghij', 4)).toBe('abcd…');
  expect(excerpt('')).toBe('');
});
