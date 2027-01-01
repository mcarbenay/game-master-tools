import { en } from './en';

export const LANGUAGES = { fr: 'Français', en: 'English' };
export type Language = keyof typeof LANGUAGES;

const KEY = 'language';

/**
 * The game master chooses one language for the whole table. Each screen remembers it,
 * to start in the right one; it cannot change without a reload.
 */
export const language: Language = localStorage.getItem(KEY) === 'en' ? 'en' : 'fr';
document.documentElement.lang = language;

/** Follows the language of the table. False when the page is about to reload in another one. */
export function speak(wanted: Language) {
  if (wanted === language) return true;
  localStorage.setItem(KEY, wanted);
  if (localStorage.getItem(KEY) !== wanted) return true; // A browser that keeps nothing would reload forever.
  location.reload();
  return false;
}

/** For dates, numbers and sorting. */
export const locale = language === 'en' ? 'en-GB' : 'fr';

/** A text of the interface. It is written in French in the code, and translated in en.ts. */
export function t(parts: TemplateStringsArray, ...values: unknown[]) {
  const french = parts.reduce((text, part, index) => `${text}{${index - 1}}${part}`);
  const text = language === 'en' ? (en[french] ?? french) : french;
  return text.replace(/\{(\d+)\}/g, (_, index) => String(values[Number(index)]));
}
