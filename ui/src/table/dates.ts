import { locale } from '../i18n';

const day = new Intl.DateTimeFormat(locale, { day: 'numeric', month: 'long' });
const dayAndYear = new Intl.DateTimeFormat(locale, { day: 'numeric', month: 'long', year: 'numeric' });

/** A day, with its year only when it is not this one. */
export function dayOf(moment: string) {
  const date = new Date(moment);
  return (date.getFullYear() === new Date().getFullYear() ? day : dayAndYear).format(date);
}
