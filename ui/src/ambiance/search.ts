import type { Sound } from './types';

export const simplify = (text: string) =>
  text
    .normalize('NFD')
    .replace(/\p{Diacritic}/gu, '')
    .toLowerCase();

/** Ignores case and accents, so "foret" finds "Forêt". */
export const matches = (sound: Sound, search: string) =>
  simplify(`${sound.name} ${sound.group ?? ''}`).includes(simplify(search.trim()));
