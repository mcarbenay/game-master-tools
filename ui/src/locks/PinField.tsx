interface Props {
  label: string;
  value: string;
  autoFocus?: boolean;
  onChange: (value: string) => void;
}

/** A code of a few digits, hidden from whoever looks over the shoulder. */
export function PinField({ label, value, autoFocus, onChange }: Props) {
  return (
    <label className="vg-field">
      {label}
      <input
        className="vg-input pin"
        type="password"
        inputMode="numeric"
        pattern="[0-9]{4,8}"
        maxLength={8}
        autoComplete="off"
        required
        autoFocus={autoFocus}
        value={value}
        onChange={(event) => onChange(event.target.value.replace(/\D/g, ''))}
      />
    </label>
  );
}
