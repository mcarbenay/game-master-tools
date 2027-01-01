import { useEffect, useState } from 'react';
import { systems, type GameSystem } from './api';
import { language, t } from './i18n';

/** Of a campaign played without a pack. */
export const OTHER_GAME = 'autre';

/** Known by every page once read, so that names do not blink. */
let known: GameSystem[] = [];
const listeners = new Set<(list: GameSystem[]) => void>();

export async function readSystems() {
  const list = await systems.list();
  known = list.sort((a, b) => a.name[language].localeCompare(b.name[language]));
  listeners.forEach((listener) => listener(known));
}

/** The game systems of this workshop, those of Viginti and those imported. */
export function useSystems() {
  const [list, setList] = useState(known);
  useEffect(() => {
    listeners.add(setList);
    readSystems().catch(() => {});
    return () => void listeners.delete(setList);
  }, []);
  return {
    systems: list,
    nameOf: (id: string) => (id === OTHER_GAME ? t`Autre jeu` : (list.find((system) => system.id === id)?.name[language] ?? id)),
  };
}
