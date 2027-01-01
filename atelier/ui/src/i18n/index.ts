import { en } from './en';

export const LANGUAGES = { fr: 'Français', en: 'English' };
export type Language = keyof typeof LANGUAGES;

const KEY = 'language';

function choose(): Language {
  const chosen = globalThis.localStorage?.getItem(KEY);
  if (chosen === 'fr' || chosen === 'en') return chosen;
  return globalThis.document && !navigator.language.startsWith('fr') ? 'en' : 'fr';
}

/** The one chosen in this browser, otherwise that of the browser. It cannot change without a reload. */
export const language = choose();
if (globalThis.document) document.documentElement.lang = language;

export const rememberLanguage = (wanted: Language) => localStorage.setItem(KEY, wanted);

/** For dates, numbers and sorting. */
export const locale = language === 'en' ? 'en-GB' : 'fr';

/** A text of the interface. It is written in French in the code, and translated in en.ts. */
export function t(parts: TemplateStringsArray, ...values: unknown[]) {
  const french = parts.reduce((text, part, index) => `${text}{${index - 1}}${part}`);
  const text = language === 'en' ? (en[french] ?? french) : french;
  return text.replace(/\{(\d+)\}/g, (_, index) => String(values[Number(index)]));
}

/** French counts zero with the singular, English with the plural. */
export const plural = (total: number, one: string, many: string) =>
  (language === 'fr' ? total < 2 : total === 1) ? one : many;
