import { useEffect, useRef, useState } from 'react';
import type { PublicRoll } from '../characters/types';
import { t } from '../i18n';
import { vigintiKit } from './kits';
import type { DiceStage } from './stage';

/** Later than this, a screen that has just opened shows the result without the throw. */
const LATE_MS = 4000;

/** Those that exist as objects. Each of them has its shape in shapes.ts. */
const ROLLING = [4, 6, 8, 10, 12, 20, 100];

export interface Column {
  roll: PublicRoll;
  /** When it was thrown, on the clock of the page. */
  since: number;
}

interface Props {
  /** One for each thrower. */
  columns: Column[];
  /** This screen cannot draw them, or no longer. */
  onFailure: () => void;
}

/** The dice of each thrower roll in their own column, then the result appears under them. */
export function DiceColumns({ columns, onFailure }: Props) {
  const canvas = useRef<HTMLCanvasElement>(null);
  const [stage, setStage] = useState<DiceStage | null>(null);
  const failed = useRef(onFailure);

  useEffect(() => {
    let left = false;
    let opened: DiceStage | undefined;
    // Heavy, and only for this screen.
    void import('./stage')
      .then(({ DiceStage }) => DiceStage.open(canvas.current!, () => failed.current()))
      .then((open) => {
        if (left) return open.close();
        opened = open;
        setStage(open);
      })
      .catch(() => !left && failed.current());
    return () => {
      left = true;
      opened?.close();
    };
  }, []);

  return (
    <div className="dice-columns">
      {columns.map((column) => (
        <DiceColumn key={column.roll.id} {...column} stage={stage} onFailure={onFailure} />
      ))}
      <canvas ref={canvas} aria-hidden="true" />
    </div>
  );
}

function DiceColumn({ roll, since, stage, onFailure }: Column & { stage: DiceStage | null; onFailure: () => void }) {
  const lane = useRef<HTMLDivElement>(null);
  const dice = roll.thrown?.length && roll.thrown.every((die) => ROLLING.includes(die.sides)) ? roll.thrown : null;
  const [settled, setSettled] = useState(!dice);
  // Later news of the room do not throw the dice again.
  const first = useRef({ id: roll.id, since, dice, onFailure });

  useEffect(() => {
    const { id, since, dice, onFailure } = first.current;
    if (!stage || !dice || !lane.current) return;
    const still = performance.now() - since > LATE_MS || matchMedia('(prefers-reduced-motion: reduce)').matches;
    try {
      stage.throwDice(id, lane.current, dice, vigintiKit, still, () => setSettled(true));
    } catch {
      onFailure();
    }
    return () => stage.remove(id);
  }, [stage]);

  return (
    <section className="dice-column" data-tone={roll.tone} aria-busy={!settled}>
      <div ref={lane} className="dice-lane" role={dice ? 'img' : undefined} aria-label={dice ? t`Dés : ${dice.map((die) => die.face).join(', ')}` : undefined} />
      <div className="dice-result" role="status">
        <strong className="vg-name">{roll.who}</strong>
        <span>{roll.roll}</span>
        {/* Already has its place while the dice roll. */}
        <p hidden={!settled}>
          {/\d/.test(roll.total) && <b>{roll.total}</b>}
          {roll.verdict && <strong className="vg-verdict">{roll.verdict}</strong>}
          {roll.expected && <span>{roll.expected}</span>}
        </p>
      </div>
    </section>
  );
}
