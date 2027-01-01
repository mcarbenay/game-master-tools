import { useState } from 'react';
import { t } from '../i18n';
import { NumberSteps } from './NumberSteps';
import { RollResult } from './RollResult';
import type { CharacterSheet, Roll, RollAnswer, RollRequest, SystemPack } from './types';
import { choicesOf, say, signed } from './useSystem';

interface Props {
  system: SystemPack;
  sheet: CharacterSheet;
  roll: Roll;
  throwDice: (request: RollRequest) => Promise<RollAnswer | null>;
  onClose: () => void;
}

/** Faces to press. Beyond, a number is typed. */
const MAX_FACES = 20;

/** One roll, from its settings to its result, with the dice of the application or those of the table. */
export function RollPanel({ system, sheet, roll, throwDice, onClose }: Props) {
  const parts = roll.add.map((part) => choicesOf(system, part));
  const limits = roll.limit ? choicesOf(system, roll.limit) : null;
  const dice = system.dice[roll.dice];

  const [picks, setPicks] = useState(() => parts.map((part) => part.only?.id ?? part.groups[0].traits[0].id));
  const [limit, setLimit] = useState(() => limits?.only?.id ?? null);
  const [bonus, setBonus] = useState(0);
  const [botchDice, setBotchDice] = useState(1);
  const [bonusDice, setBonusDice] = useState(0);
  const [allOut, setAllOut] = useState(false);
  const [typed, setTyped] = useState<number[] | null>(null);
  const [answer, setAnswer] = useState<RollAnswer | null>(null);
  const [busy, setBusy] = useState(false);

  const play = async (faces: number[] | null) => {
    setBusy(true);
    const next = await throwDice({ rollId: roll.id, picks, limit, options: { bonus, botchDice, bonusDice, allOut }, typed: faces });
    setBusy(false);
    if (!next) return;
    setTyped(faces);
    setAnswer(next);
  };

  const again = () => {
    setTyped(null);
    setAnswer(null);
  };

  const valueOf = (id: string) => sheet.traits[id] ?? sheet.gauges[id]?.value ?? 0;
  const score = picks.reduce((sum, id) => sum + valueOf(id), 0) + bonus + (dice.method === 'under' ? 0 : sheet.penalty);

  const head = (
    <div className="zone-head">
      <h2>{say(roll.name)}</h2>
      <button type="button" className="vg-button" onClick={onClose}>
        {t`Retour`}
      </button>
    </div>
  );

  if (answer?.entry) {
    return (
      <section className="roll-panel">
        {head}
        <RollResult {...answer.entry.reading} roll={answer.entry.roll} />
        {answer.entry.reading.faces.length > 0 && !typed && (
          <p className="vg-quiet">{t`Dés : ${answer.entry.reading.faces.join(', ')}`}</p>
        )}
        <button type="button" className="vg-button is-primary main-action" onClick={again}>
          {t`Refaire ce jet`}
        </button>
      </section>
    );
  }

  if (answer?.next) {
    const { text, min, max, die } = answer.next;
    const enter = (value: number) => void play([...(typed ?? []), value]);
    return (
      <section className="roll-panel">
        {head}
        <p role="status">{text}</p>
        {max - min < MAX_FACES ? (
          <div className="faces">
            {Array.from({ length: max - min + 1 }, (_, index) => min + index).map((value) => (
              <button key={value} type="button" className="vg-button" disabled={busy} onClick={() => enter(value)}>
                {/* Ten-sided dice have a zero. */}
                {die === 10 && value === 10 ? 0 : value}
              </button>
            ))}
          </div>
        ) : (
          <TypedNumber key={typed?.length} min={min} max={max} busy={busy} onEnter={enter} />
        )}
        <button type="button" className="vg-link" onClick={again}>
          {t`Recommencer`}
        </button>
      </section>
    );
  }

  return (
    <section className="roll-panel">
      {head}
      {parts.map((part, index) =>
        part.only ? (
          <div key={index} className="gauge-line">
            <span>{part.only.name}</span>
            <strong>{valueOf(part.only.id)}</strong>
          </div>
        ) : (
          <label key={index} className="vg-field">
            {part.groups.map((group) => say(group.name)).join(', ')}
            <TraitSelect
              groups={part.groups}
              value={picks[index]}
              valueOf={valueOf}
              onChange={(id) => setPicks(picks.map((pick, i) => (i === index ? id : pick)))}
            />
          </label>
        ),
      )}
      {limits && (
        <label className="vg-field">
          {t`Limite`}
          {limits.only ? (
            <span>{`${limits.only.name} ${valueOf(limits.only.id)}`}</span>
          ) : (
            <TraitSelect groups={limits.groups} value={limit ?? ''} valueOf={valueOf} none={t`Aucune`} onChange={(id) => setLimit(id || null)} />
          )}
        </label>
      )}
      <div className="gauge-line">
        <span>{dice.method === 'pool' ? t`Dés en plus ou en moins` : t`Bonus ou malus`}</span>
        <NumberSteps label={t`Bonus`} value={bonus} min={-99} max={99} onChange={setBonus} />
      </div>
      {dice.botchOn !== null && (
        <div className="gauge-line">
          <span>{t`Dés de désastre`}</span>
          <NumberSteps label={t`Dés de désastre`} value={botchDice} min={1} max={10} onChange={setBotchDice} />
        </div>
      )}
      {dice.bonusDice > 0 && (
        <div className="gauge-line">
          <span>{t`Dés bonus ou malus`}</span>
          <NumberSteps label={t`Dés bonus`} value={bonusDice} min={-dice.bonusDice} max={dice.bonusDice} onChange={setBonusDice} />
        </div>
      )}
      {dice.explodeOn !== null && (
        <label className="check">
          <input type="checkbox" checked={allOut} onChange={(event) => setAllOut(event.target.checked)} />
          {t`Se dépasser : les ${dice.explodeOn} relancent, sans limite`}
        </label>
      )}
      <div className="gauge-line">
        <span>{dice.method === 'pool' ? t`Dés à lancer` : t`Score`}</span>
        <strong>{dice.method === 'sum' ? signed(score) : Math.max(0, score)}</strong>
      </div>
      <button type="button" className="vg-button is-primary main-action" disabled={busy} onClick={() => void play(null)}>
        {t`Lancer les dés`}
      </button>
      <button type="button" className="vg-button main-action" disabled={busy} onClick={() => void play([])}>
        {t`J'ai mes vrais dés`}
      </button>
    </section>
  );
}

interface TraitSelectProps {
  groups: SystemPack['traits'];
  value: string;
  valueOf: (id: string) => number;
  /** The choice of taking none of them. */
  none?: string;
  onChange: (id: string) => void;
}

function TraitSelect({ groups, value, valueOf, none, onChange }: TraitSelectProps) {
  return (
    <select className="vg-input" value={value} onChange={(event) => onChange(event.target.value)}>
      {none !== undefined && <option value="">{none}</option>}
      {groups.map((group) => (
        <optgroup key={group.id} label={say(group.name)}>
          {group.traits.map((trait) => (
            <option key={trait.id} value={trait.id}>
              {`${say(trait.name)} ${valueOf(trait.id)}`}
            </option>
          ))}
        </optgroup>
      ))}
    </select>
  );
}

function TypedNumber({ min, max, busy, onEnter }: { min: number; max: number; busy: boolean; onEnter: (value: number) => void }) {
  const [text, setText] = useState('');
  const value = Number(text);
  const fits = text.trim() !== '' && Number.isInteger(value) && value >= min && value <= max;
  return (
    <form
      className="input-row"
      onSubmit={(event) => {
        event.preventDefault();
        if (fits) onEnter(value);
      }}
    >
      <input
        className="vg-input"
        inputMode="numeric"
        autoFocus
        aria-label={t`Résultat, de ${min} à ${max}`}
        placeholder={t`De ${min} à ${max}`}
        value={text}
        onChange={(event) => setText(event.target.value)}
      />
      <button type="submit" className="vg-button is-primary" disabled={!fits || busy}>
        {t`Valider`}
      </button>
    </form>
  );
}
