import { t } from './i18n';

/** Shapes offered with the name of a new item. Everything can be changed afterwards. */
export const commonItems: { name: string; shape: string[]; blocking: boolean }[] = [
  { name: t`Table ronde`, shape: ['##', '##'], blocking: true },
  { name: t`Table longue`, shape: ['###'], blocking: true },
  { name: t`Chaise`, shape: ['#'], blocking: false },
  { name: t`Banc`, shape: ['##'], blocking: false },
  { name: t`Lampe`, shape: ['#'], blocking: true },
  { name: t`Coffre`, shape: ['#'], blocking: true },
  { name: t`Tonneau`, shape: ['#'], blocking: true },
  { name: t`Lit`, shape: ['#', '#'], blocking: true },
  { name: t`Armoire`, shape: ['##'], blocking: true },
  { name: t`Comptoir`, shape: ['####', '#...'], blocking: true },
  { name: t`Colonne`, shape: ['#'], blocking: true },
  { name: t`Porte`, shape: ['#'], blocking: false },
  { name: t`Escalier`, shape: ['##', '##'], blocking: false },
  { name: t`Tapis`, shape: ['###', '###'], blocking: false },
];
