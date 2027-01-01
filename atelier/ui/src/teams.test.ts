import { expect, test } from 'vitest';
import { gamesOf, gaugeText, playedScenes, type JournalLine, type Pack } from './teams';

const line = (id: string, kind: JournalLine['kind'], more: Partial<JournalLine> = {}): JournalLine => ({
  id,
  kind,
  at: `2027-01-0${id}T20:00:00Z`,
  text: id,
  ...more,
});

test('cuts the journal into games, the latest first', () => {
  const games = gamesOf([line('1', 'note'), line('2', 'game'), line('3', 'scene'), line('4', 'note'), line('5', 'game')]);
  expect(games.map((game) => [game.start?.id, game.lines.map((one) => one.id)])).toEqual([
    ['5', []],
    ['2', ['3', '4']],
    [undefined, ['1']],
  ]);
});

test('a scene keeps the day it was first played', () => {
  const played = playedScenes([line('1', 'scene', { sceneId: 'a' }), line('2', 'note'), line('3', 'scene', { sceneId: 'a' })]);
  expect([...played]).toEqual([['a', '2027-01-01T20:00:00Z']]);
});

test('tells a gauge, filled in or not', () => {
  const gauge = (type: Pack['gauges'][number]['type']) => ({
    id: 'g',
    name: 'G',
    type,
    start: 1,
    max: 9,
    levels: [{ name: 'Reposé' }, { name: { fr: 'Las', en: 'Weary' } }],
  });
  expect(gaugeText(gauge('points'), undefined)).toBe('1 / 9');
  expect(gaugeText(gauge('boxes'), { value: 3, max: 12 })).toBe('3 / 12');
  expect(gaugeText(gauge('levels'), { value: 0 })).toBe('Reposé');
  expect(gaugeText(gauge('wounds'), { value: 0, counts: [2, 0] })).toBe('2 Reposé');
  expect(gaugeText(gauge('wounds'), undefined)).toBe('0');
});
