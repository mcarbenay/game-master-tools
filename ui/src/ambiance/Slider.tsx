import { useEffect, useRef, useState } from 'react';

const SEND_EVERY_MS = 60;
const SETTLE_MS = 400;

interface Props {
  label: string;
  value: number;
  onChange: (value: number) => void;
}

/** Volume slider: follows the finger at once, and the other screens when nobody touches it. */
export function Slider({ label, value, onChange }: Props) {
  const [local, setLocal] = useState<number | null>(null);
  const lastSent = useRef(0);
  const pending = useRef<number | undefined>(undefined);
  const settle = useRef<number | undefined>(undefined);

  useEffect(
    () => () => {
      window.clearTimeout(pending.current);
      window.clearTimeout(settle.current);
    },
    [],
  );

  const change = (next: number) => {
    setLocal(next);
    window.clearTimeout(pending.current);
    window.clearTimeout(settle.current);
    const emit = () => {
      lastSent.current = performance.now();
      onChange(next);
    };
    const wait = SEND_EVERY_MS - (performance.now() - lastSent.current);
    if (wait <= 0) emit();
    else pending.current = window.setTimeout(emit, wait);
    settle.current = window.setTimeout(() => setLocal(null), SETTLE_MS);
  };

  const percent = Math.round((local ?? value) * 100);
  return (
    <input
      type="range"
      className="slider vg-slider"
      min={0}
      max={100}
      value={percent}
      aria-label={label}
      aria-valuetext={`${percent} %`}
      style={{ '--fill': `${percent}%` } as React.CSSProperties}
      onChange={(event) => change(Number(event.target.value) / 100)}
    />
  );
}
