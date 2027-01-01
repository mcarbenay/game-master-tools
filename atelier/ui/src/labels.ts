import type { GameSystem, LoreType, MediaKind } from './api';
import { t } from './i18n';

export const GAMES: Record<GameSystem, string> = {
  'ars-magica': 'Ars Magica',
  cthulhu: t`L’Appel de Cthulhu`,
  shadowrun: 'Shadowrun',
  autre: t`Autre jeu`,
};

export const LORE_TYPES: Record<LoreType, { one: string; many: string }> = {
  lieu: { one: t`Lieu`, many: t`Lieux` },
  pnj: { one: t`PNJ`, many: t`PNJ` },
  groupe: { one: t`Groupe`, many: t`Groupes` },
  secret: { one: t`Secret`, many: t`Secrets` },
};

export const loreTypes = Object.keys(LORE_TYPES) as LoreType[];

/** How a type is written in the address of the page. */
export const LORE_SLUGS: Record<LoreType, string> = { lieu: 'place', pnj: 'npc', groupe: 'group', secret: 'secret' };

export const MEDIA_KINDS: Record<MediaKind, { one: string; many: string }> = {
  image: { one: t`Image`, many: t`Images` },
  musique: { one: t`Musique`, many: t`Musiques` },
  fond: { one: t`Fond sonore`, many: t`Fonds sonores` },
  effet: { one: t`Effet`, many: t`Effets` },
};

export const mediaKinds = Object.keys(MEDIA_KINDS) as MediaKind[];
export const soundKinds = mediaKinds.filter((kind) => kind !== 'image');
