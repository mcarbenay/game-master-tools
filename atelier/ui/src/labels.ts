import type { GameSystem, LoreType } from './api';

export const GAMES: Record<GameSystem, string> = {
  'ars-magica': 'Ars Magica',
  cthulhu: 'L’Appel de Cthulhu',
  shadowrun: 'Shadowrun',
  autre: 'Autre jeu',
};

export const LORE_TYPES: Record<LoreType, { one: string; many: string }> = {
  lieu: { one: 'Lieu', many: 'Lieux' },
  pnj: { one: 'PNJ', many: 'PNJ' },
  groupe: { one: 'Groupe', many: 'Groupes' },
  secret: { one: 'Secret', many: 'Secrets' },
};

export const loreTypes = Object.keys(LORE_TYPES) as LoreType[];
export const isLoreType = (value: string | null): value is LoreType => value !== null && value in LORE_TYPES;
