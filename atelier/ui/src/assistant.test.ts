import { expect, test } from 'vitest';
import { fieldsOf, seriesOf, type Change } from './assistant';

const change = (id: string, at: string, more: Partial<Change> = {}): Change => ({
  id,
  at: `2027-01-01T${at}:00Z`,
  by: 'Claude',
  kind: 'lore',
  documentId: id,
  name: id,
  created: false,
  undoneAt: null,
  before: {},
  after: {},
  ...more,
});

test('groups what was done in one go', () => {
  const changes = [change('5', '20:00', { by: 'Autre' }), change('4', '20:00'), change('3', '19:45'), change('2', '19:20'), change('1', '12:00')];
  expect(seriesOf(changes).map((series) => series.map((one) => one.id))).toEqual([['5'], ['4', '3', '2'], ['1']]);
});

test('tells what changed, field by field', () => {
  const edited = change('1', '20:00', {
    before: { text: '', knownToPlayers: false, type: 'Npc', loreIds: [] },
    after: { text: 'Il ment à [@Berthe](fiche:b).', knownToPlayers: true, type: 'Secret', loreIds: ['b'] },
  });
  expect(fieldsOf(edited, () => 'Berthe').map(({ field, before, after }) => [field, before, after])).toEqual([
    ['type', 'PNJ', 'Secret'],
    ['text', '', 'Il ment à @Berthe.'],
    ['knownToPlayers', 'Inconnu des joueurs', 'Connu des joueurs'],
    ['loreIds', '', 'Berthe'],
  ]);
});

test('a new document shows only what it holds', () => {
  const created = change('1', '20:00', { created: true, after: { name: 'La tour', text: 'Haute.', acting: '', knownToPlayers: false } });
  expect(fieldsOf(created, String).map((one) => one.field)).toEqual(['text']);
});

test('tells the images, the sounds and the light in words', () => {
  const edited = change('1', '20:00', {
    kind: 'ambiance',
    before: { music: { mode: 'Silence', mediaId: null, volume: 70 }, backgrounds: [], light: null, general: false },
    after: {
      music: { mode: 'Play', mediaId: 'a', volume: 40 },
      backgrounds: [{ mediaId: 'b', volume: 20 }],
      light: { color: '#ff8800', power: 60, movement: 'Candle', color2: null, color3: null },
      general: true,
    },
  });
  expect(fieldsOf(edited, (id) => id.toUpperCase()).map(({ field, before, after }) => [field, before, after])).toEqual([
    ['music', 'Silence', 'A (40 %)'],
    ['backgrounds', '', 'B (20 %)'],
    ['light', '', '#ff8800, Bougie, 60 %'],
    ['general', 'Non', 'Oui'],
  ]);
  const item = change('2', '20:00', { kind: 'item', before: { shape: ['#'], imageId: null }, after: { shape: ['##', '#.'], imageId: 'c' } });
  expect(fieldsOf(item, (id) => id.toUpperCase()).map((one) => one.after)).toEqual(['##\n#.', 'C']);
});
