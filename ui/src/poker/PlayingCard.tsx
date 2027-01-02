import { t } from '../i18n';

const values: Record<string, string> = { T: '10', J: t`V`, Q: t`D`, K: t`R`, A: t`A` };

/** Drawn rather than written: many phones turn the characters into emojis. */
const suits: Record<string, { name: string; path: string }> = {
  s: { name: t`pique`, path: 'M12 2C9 7 3 9 3 14.5A4.5 4.5 0 0 0 11 17c0 2-1 4-2.5 5h7C14 21 13 19 13 17a4.5 4.5 0 0 0 8-2.5C21 9 15 7 12 2z' },
  h: { name: t`cœur`, path: 'M12 21.5C7 17 2.5 13 2.5 8.3A5 5 0 0 1 12 6a5 5 0 0 1 9.5 2.3C21.5 13 17 17 12 21.5z' },
  d: { name: t`carreau`, path: 'M12 1.5 20 12l-8 10.5L4 12z' },
  c: { name: t`trèfle`, path: 'M12 2a4.6 4.6 0 0 0-4 6.9A4.6 4.6 0 1 0 11 16.5c0 2.5-1 4.5-2.5 5.5h7C14 21 13 19 13 16.5a4.6 4.6 0 1 0 3-7.6A4.6 4.6 0 0 0 12 2z' },
};

interface Props {
  /** null for its back. */
  card: string | null;
  /** Does not count among the winning ones. */
  dim?: boolean;
}

export function PlayingCard({ card, dim = false }: Props) {
  if (!card) return <span className="poker-card is-back" role="img" aria-label={t`Carte cachée`} />;
  const value = values[card[0]] ?? card[0];
  const { name, path } = suits[card[1]];
  return (
    <span className={`poker-card${'hd'.includes(card[1]) ? ' is-red' : ''}${dim ? ' is-dim' : ''}`} role="img" aria-label={t`${value} de ${name}`}>
      <b>{value}</b>
      <svg viewBox="0 0 24 24" aria-hidden="true">
        <path d={path} />
      </svg>
    </span>
  );
}
