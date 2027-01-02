import { useEffect, useState } from 'react';

interface Props {
  label: string;
  value: string;
  required?: boolean;
  onSave: (value: string) => void;
}

/** A short text, saved once the writing is over. */
export function TextField({ label, value, required = false, onSave }: Props) {
  const [text, setText] = useState(value);
  useEffect(() => setText(value), [value]);
  const save = () => {
    const next = text.trim();
    if (next === value) return;
    if (next || !required) onSave(next);
    else setText(value);
  };
  return (
    <label className="vg-field">
      {label}
      <input
        className="vg-input"
        maxLength={60}
        value={text}
        onChange={(event) => setText(event.target.value)}
        onBlur={save}
        onKeyDown={(event) => event.key === 'Enter' && event.currentTarget.blur()}
      />
    </label>
  );
}
