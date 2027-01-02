import { t } from '../i18n';
import type { Die, RollTone } from './types';

interface Props {
  total: string;
  verdict: string;
  tone: RollTone;
  roll: string;
  who?: string;
  note?: string;
  /** Left out of what was written before they were kept. */
  dice?: Die[] | null;
  /** What was needed. Players do not receive it when it is hidden. */
  expected?: string | null;
  expectedHidden?: boolean;
}

const classes: Record<RollTone, string> = { neutral: '', good: ' is-good', bad: '', disaster: ' is-disaster' };

/** The result of a roll, the same on every screen. */
export function RollResult({ total, verdict, tone, roll, who, note, dice, expected, expectedHidden }: Props) {
  // A word does not fit in the dial.
  const number = /\d/.test(total);
  const told = [expected && expectedHidden ? t`${expected} (caché aux joueurs)` : expected, note].filter(Boolean).join(' ');
  return (
    <div className={`vg-result${classes[tone]}`} role="status">
      <div className="vg-dial">
        <strong>{number ? total : '✕'}</strong>
      </div>
      <span>
        {who && (
          <>
            <strong>{who}</strong>
            <br />
          </>
        )}
        {roll}
        {verdict && (
          <>
            <br />
            <strong className="vg-verdict">{verdict}</strong>
          </>
        )}
        {dice && dice.length > 0 && (
          <span className="dice" role="img" aria-label={t`Dés : ${dice.map((die) => die.face).join(', ')}`}>
            {dice.map((die, index) => (
              <i key={index} data-tone={die.tone} data-risk={die.risk || undefined}>
                {die.face}
              </i>
            ))}
          </span>
        )}
        {told && (
          <>
            {!dice?.length && <br />}
            <span className="vg-quiet">{told}</span>
          </>
        )}
      </span>
    </div>
  );
}
