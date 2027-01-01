import { useEffect, useState } from 'react';
import { t } from '../i18n';

interface Props {
  label: string;
  value: number;
  min: number;
  max: number;
  onChange: (value: number) => void;
}

/** A number to change by one, or to type. */
export function NumberSteps({ label, value, min, max, onChange }: Props) {
  const [typed, setTyped] = useState(String(value));
  useEffect(() => setTyped(String(value)), [value]);

  const commit = () => {
    const next = Math.round(Number(typed.replace('−', '-')));
    if (typed.trim() && Number.isFinite(next)) {
      const kept = Math.min(max, Math.max(min, next));
      setTyped(String(kept));
      if (kept !== value) onChange(kept);
    } else {
      setTyped(String(value));
    }
  };

  return (
    <span className="steps">
      <button
        type="button"
        className="vg-button is-icon"
        aria-label={t`${label}, moins`}
        disabled={value <= min}
        onClick={() => onChange(value - 1)}
      >
        −
      </button>
      <input
        className="vg-input"
        inputMode={min < 0 ? 'text' : 'numeric'}
        aria-label={label}
        value={typed}
        onFocus={(event) => event.target.select()}
        onChange={(event) => setTyped(event.target.value)}
        onBlur={commit}
        onKeyDown={(event) => event.key === 'Enter' && event.currentTarget.blur()}
      />
      <button
        type="button"
        className="vg-button is-icon"
        aria-label={t`${label}, plus`}
        disabled={value >= max}
        onClick={() => onChange(value + 1)}
      >
        +
      </button>
    </span>
  );
}
