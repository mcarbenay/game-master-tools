import { expect, test } from 'vitest';
import type { Scene, Session } from './api';
import { entryText, gamesOf, gaugeText, playedScenes, progressIn, type JournalLine, type Pack } from './teams';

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
  expect(gaugeText({ ...gauge('points'), max: null }, undefined, 4)).toBe('4');
  expect(gaugeText({ ...gauge('points'), max: '(con + siz) / 10' }, { value: 4, max: 12 })).toBe('4 / 12');
  expect(gaugeText({ ...gauge('points'), start: 'pow', max: '99 - mythos' }, undefined)).toBe('0');
  expect(gaugeText(gauge('levels'), { value: 0 })).toBe('Reposé');
  expect(gaugeText(gauge('wounds'), { value: 0, counts: [2, 0] })).toBe('2 Reposé');
  expect(gaugeText(gauge('wounds'), undefined)).toBe('0');
});

test('a team stands in the last session it has entered, or just after', () => {
  const sessions = ['a', 'b', 'c'].map((id) => ({ id }) as Session);
  const scenes = ['a1', 'a2', 'b1', 'b2', 'c1'].map((id) => ({ id, sessionId: id[0] }) as Scene);
  const where = (...ids: string[]) => {
    const played = new Map(ids.map((id, index) => [id, `2027-01-0${index + 1}`]));
    return progressIn(sessions, scenes, played).map((one) => `${one.done}/${one.total}${one.current ? ' here' : ''}`);
  };
  expect(where()).toEqual(['0/2 here', '0/2', '0/1']);
  expect(where('a1')).toEqual(['1/2 here', '0/2', '0/1']);
  expect(where('a1', 'b2')).toEqual(['1/2', '1/2 here', '0/1']);
  expect(where('a1', 'b1', 'b2')).toEqual(['1/2', '2/2', '0/1 here']);
  expect(where('c1')).toEqual(['0/2', '0/2', '1/1']);
  expect(progressIn(sessions, scenes, new Map([['a2', '2027-01-02'], ['a1', '2027-01-01']]))[0].playedAt).toBe('2027-01-01');
});

test('tells what was written in a line, with the names of its traits', () => {
  const list = { id: 'assets', name: 'Atouts', fields: [{ id: 'effect', name: 'Effet' }, { id: 'level', name: 'Niveau' }, { id: 'for', name: 'Pour', type: 'trait' }] };
  const pack: Pack = { gauges: [], traits: [{ id: 'skills', name: '', traits: [{ id: 'stealth', name: 'Furtivité' }] }], lists: [list] };
  expect(entryText(pack, list, { effect: 'Discret', for: 'stealth' })).toBe('Effet : Discret · Pour : Furtivité');
  expect(entryText(pack, list, {})).toBe('');
});
