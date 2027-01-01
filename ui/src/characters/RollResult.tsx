import type { RollTone } from './types';

interface Props {
  total: string;
  verdict: string;
  tone: RollTone;
  roll: string;
  who?: string;
  note?: string;
}

const classes: Record<RollTone, string> = { neutral: '', good: ' is-good', bad: '', disaster: ' is-disaster' };

/** The result of a roll, the same on every screen. */
export function RollResult({ total, verdict, tone, roll, who, note }: Props) {
  // A word does not fit in the dial.
  const number = /\d/.test(total);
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
        {note && (
          <>
            <br />
            <span className="vg-quiet">{note}</span>
          </>
        )}
      </span>
    </div>
  );
}
