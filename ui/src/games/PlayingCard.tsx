import { t } from '../i18n';

/** T is the ten of the poker, and C the knight of the tarot. */
const letters: Record<string, string> = { T: '10', J: t`V`, Q: t`D`, K: t`R`, A: t`A` };
const words: Record<string, string> = { T: '10', J: t`valet`, C: t`cavalier`, Q: t`dame`, K: t`roi`, A: t`as` };

/** Drawn rather than written: many phones turn the characters into emojis. */
const suits: Record<string, { name: string; path: string }> = {
  s: { name: t`pique`, path: 'M12 2C9 7 3 9 3 14.5A4.5 4.5 0 0 0 11 17c0 2-1 4-2.5 5h7C14 21 13 19 13 17a4.5 4.5 0 0 0 8-2.5C21 9 15 7 12 2z' },
  h: { name: t`cœur`, path: 'M12 21.5C7 17 2.5 13 2.5 8.3A5 5 0 0 1 12 6a5 5 0 0 1 9.5 2.3C21.5 13 17 17 12 21.5z' },
  d: { name: t`carreau`, path: 'M12 1.5 20 12l-8 10.5L4 12z' },
  c: { name: t`trèfle`, path: 'M12 2a4.6 4.6 0 0 0-4 6.9A4.6 4.6 0 1 0 11 16.5c0 2.5-1 4.5-2.5 5.5h7C14 21 13 19 13 16.5a4.6 4.6 0 1 0 3-7.6A4.6 4.6 0 0 0 12 2z' },
  t: { name: t`atout`, path: 'M12 1.5l2.6 7.2 7.4.3-5.8 4.6 2 7.4-6.2-4.2L5.8 21l2-7.4L2 9l7.4-.3z' },
};

const EXCUSE = '0t';
export const suitOf = (card: string) => card.slice(-1);
export const valueOf = (card: string) => card.slice(0, -1);
export const suitName = (suit: string) => suits[suit].name;

export function cardName(card: string) {
  if (card === EXCUSE) return t`Excuse`;
  const value = words[valueOf(card)] ?? valueOf(card);
  return suitOf(card) === 't' ? t`${value} d'atout` : t`${value} de ${suitName(suitOf(card))}`;
}

export const SuitIcon = ({ suit }: { suit: string }) => (
  <svg className={`suit-icon${'hd'.includes(suit) ? ' is-red' : ''}`} viewBox="0 0 24 24" aria-hidden="true">
    <path d={suits[suit].path} />
  </svg>
);

interface Props {
  /** Its value, then its suit. null for its back. */
  card: string | null;
  /** Does not count among the winning ones. */
  dim?: boolean;
}

export function PlayingCard({ card, dim = false }: Props) {
  if (!card) return <span className="playing-card is-back" role="img" aria-label={t`Carte cachée`} />;
  const suit = suitOf(card);
  const kind = suit === 't' ? ' is-trump' : 'hd'.includes(suit) ? ' is-red' : '';
  return (
    <span className={`playing-card${kind}${dim ? ' is-dim' : ''}`} role="img" aria-label={cardName(card)}>
      <b>{card === EXCUSE ? 'Ex.' : (letters[valueOf(card)] ?? valueOf(card))}</b>
      <svg viewBox="0 0 24 24" aria-hidden="true">
        <path d={suits[suit].path} />
      </svg>
    </span>
  );
}
