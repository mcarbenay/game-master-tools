import { expect, test } from 'vitest';
import type { Scene } from './api';
import { formatDate, inOrder, loreIdsOf, missingIn, placeAt } from './scenario';

const items = (...positions: number[]) => positions.map((position, index) => ({ id: 'abcdef'[index], position }));

const orderAfter = (list: { id: string; position: number }[], id: string, index: number) => {
  const changes = new Map(placeAt(list, id, index).map((change) => [change.id, change.position]));
  return inOrder(list.map((item) => ({ ...item, position: changes.get(item.id) ?? item.position })))
    .map((item) => item.id)
    .join('');
};

test.each([
  ['a', 2, 'bca'],
  ['a', Infinity, 'bca'],
  ['c', 0, 'cab'],
  ['a', 1, 'bac'],
  ['b', 1, 'abc'],
])('moves %s to index %i', (id, index, expected) => {
  expect(orderAfter(items(1, 2, 3), id, index)).toBe(expected);
  expect(placeAt(items(1, 2, 3), id, index)).toHaveLength(1);
});

test('numbers everything again when two neighbours share a position', () => {
  expect(orderAfter(items(1, 1, 5), 'c', 1)).toBe('acb');
});

test('stays in order after many moves to the same place', () => {
  let list = items(1, 2, 3);
  for (let i = 0; i < 200; i++) {
    const id = i % 2 ? 'b' : 'c';
    const changes = new Map(placeAt(list, id, 1).map((change) => [change.id, change.position]));
    list = list.map((item) => ({ ...item, position: changes.get(item.id) ?? item.position }));
    expect(inOrder(list)[1].id).toBe(id);
  }
});

const scene = (changes: Partial<Scene>): Scene => ({
  id: 's', version: 1, name: 'Crypte', updatedAt: '', campaignId: 'c', sessionId: null, text: '', reminders: '',
  ambianceId: null, imageId: null, mapId: null, loreIds: [], nextIds: [], position: 1, ...changes,
});

test('gathers the entries mentioned and added', () => {
  expect([...loreIdsOf(scene({ text: 'Voir [@Berthe](fiche:b)', loreIds: ['a', 'b'] }))].sort()).toEqual(['a', 'b']);
});

test('tells what is missing, deleted things included', () => {
  expect(missingIn(scene({}), new Set(), new Set(), new Set())).toEqual(['texte', 'ambiance', 'illustration ou carte']);
  const complete = scene({ text: 'x', ambianceId: 'a', imageId: 'i' });
  expect(missingIn(complete, new Set(['a']), new Set(['i']), new Set())).toEqual([]);
  expect(missingIn(complete, new Set(), new Set(['i']), new Set())).toEqual(['ambiance']);
  const withMap = scene({ text: 'x', ambianceId: 'a', mapId: 'm' });
  expect(missingIn(withMap, new Set(['a']), new Set(), new Set(['m']))).toEqual([]);
});

test('shows a date as it was written', () => {
  expect(formatDate('2027-01-09')).toBe('9 janvier 2027');
});
