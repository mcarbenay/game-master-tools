import { useEffect, useRef, useState } from 'react';
import { t } from '../i18n';
import { NumberSteps } from './NumberSteps';
import type { Choice, Chosen, DiceMethod, Prepared, PreparedChoice } from './types';
import { say } from './useSystem';

export const nothingChosen: Chosen = { values: {}, options: {}, lines: {} };

/** Asks the server what the choices are worth, each time something changes. Only the last answer counts. */
export function usePrepared(prepare: () => Promise<Prepared | null>, changes: unknown[]) {
  const [prepared, setPrepared] = useState<Prepared | null>(null);
  const asked = useRef(0);
  useEffect(() => {
    const turn = ++asked.current;
    void prepare().then((next) => turn === asked.current && next && setPrepared(next));
    // What is asked only depends on these.
  }, changes);
  return prepared;
}

interface Props {
  dice: DiceMethod;
  prepared: Prepared | null;
  chosen: Chosen;
  onChange: (chosen: Chosen) => void;
}

/** What the player decides before the throw. The rules of the game say what there is to choose. */
export function Choices({ dice, prepared, chosen, onChange }: Props) {
  const choices = dice.choices ?? [];

  const change = (choice: Choice, part: { value?: number; option?: number; lines?: string[] }) => {
    const values = { ...chosen.values };
    const options = { ...chosen.options };
    delete values[choice.id];
    delete options[choice.id];
    // What comes after goes back to the option in use, whose worth may have changed.
    for (const later of choices.slice(choices.indexOf(choice) + 1)) {
      if (later.type === 'number' && later.options) delete values[later.id];
    }
    if (part.value !== undefined) values[choice.id] = part.value;
    if (part.option !== undefined) options[choice.id] = part.option;
    onChange({ values, options, lines: part.lines ? { ...chosen.lines, [choice.id]: part.lines } : chosen.lines });
  };

  return choices.map((choice) => {
    const state = prepared?.choices.find((one) => one.id === choice.id);
    return state && <ChoiceFields key={choice.id} choice={choice} state={state} chosen={chosen} change={(part) => change(choice, part)} />;
  });
}

interface FieldsProps {
  choice: Choice;
  state: PreparedChoice;
  chosen: Chosen;
  change: (part: { value?: number; option?: number; lines?: string[] }) => void;
}

function ChoiceFields({ choice, state, chosen, change }: FieldsProps) {
  const name = say(choice.name);
  const { min, max, lines } = state;
  // The answer of the server is on its way.
  const value = Math.min(max, Math.max(min, chosen.values[choice.id] ?? state.value));
  const ticked = chosen.lines[choice.id] ?? [];
  const reminders = lines.filter((line) => line.value === null).map((line) => line.name);

  if (choice.type === 'check')
    return (
      <label className="check">
        <input type="checkbox" checked={value === 1} onChange={(event) => change({ value: event.target.checked ? 1 : 0 })} />
        <span>
          {name}
          {reminders.length > 0 && <small className="vg-quiet">{reminders.join(', ')}</small>}
        </span>
      </label>
    );

  return (
    <>
      {lines.map(
        (line) =>
          line.value !== null && (
            <label key={line.id} className="check">
              <input
                type="checkbox"
                checked={ticked.includes(line.id)}
                onChange={(event) => change({ lines: event.target.checked ? [...ticked, line.id] : ticked.filter((id) => id !== line.id) })}
              />
              <span>
                {`${line.name} (${name} : ${line.value})`}
                {line.only && <small>{t`Seulement pour : ${line.only}`}</small>}
                {line.detail && <small className="vg-quiet">{line.detail}</small>}
              </span>
            </label>
          ),
      )}
      {reminders.length > 0 && <small className="vg-quiet">{reminders.join(', ')}</small>}
      {choice.options && (
        <div className={choice.type === 'number' ? 'vg-segments option-worth' : 'vg-segments'} role="group" aria-label={name}>
          {choice.options.map((option, rank) => (
            <button key={rank} type="button" className="vg-button" aria-pressed={rank === state.option} onClick={() => change({ option: rank })}>
              {say(option.name)}
              {choice.type === 'number' && <small>{state.options[rank]}</small>}
            </button>
          ))}
        </div>
      )}
      {choice.type === 'number' && (
        <div className="gauge-line">
          <span>{name}</span>
          <NumberSteps label={name} value={value} min={min} max={max} onChange={(next) => change({ value: next })} />
        </div>
      )}
    </>
  );
}
