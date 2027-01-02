import { useState } from 'react';
import { t } from '../i18n';
import { Choices, nothingChosen, usePrepared } from './Choices';
import { RollResult } from './RollResult';
import type { CharacterSheet, Prepared, Roll, RollAnswer, RollRequest, SystemPack } from './types';
import { choicesOf, difficultyText, say, signed } from './useSystem';

interface Props {
  system: SystemPack;
  sheet: CharacterSheet;
  teamGauges: Record<string, number>;
  roll: Roll;
  prepare: (request: RollRequest) => Promise<Prepared | null>;
  throwDice: (request: RollRequest) => Promise<RollAnswer | null>;
  onClose: () => void;
}

/** Faces to press. Beyond, a number is typed. */
const MAX_FACES = 20;

/** One roll, from its settings to its result, with the dice of the application or those of the table. */
export function RollPanel({ system, sheet, teamGauges, roll, prepare, throwDice, onClose }: Props) {
  const parts = roll.add.map((part) => choicesOf(system, part));
  const limits = roll.limit ? choicesOf(system, roll.limit) : null;
  const dice = system.dice[roll.dice];

  const [picks, setPicks] = useState(() => parts.map((part) => part.only?.id ?? part.groups[0].traits[0].id));
  const [limit, setLimit] = useState(() => limits?.only?.id ?? null);
  const [chosen, setChosen] = useState(nothingChosen);
  const [typed, setTyped] = useState<number[] | null>(null);
  const [answer, setAnswer] = useState<RollAnswer | null>(null);
  /** The dice of the last result are being thrown again. */
  const [rethrowing, setRethrowing] = useState(false);
  /** The gauge that pays for it. */
  const [paying, setPaying] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);

  const valueOf = (id: string) => sheet.traits[id] ?? sheet.gauges[id]?.value ?? 0;
  const request: RollRequest = { rollId: roll.id, picks, limit, chosen, typed: null, again: false, price: null };
  const prepared = usePrepared(() => prepare(request), [sheet, roll.id, picks, limit, chosen]);

  const play = async (faces: number[] | null, rethrow = false, price = paying) => {
    setBusy(true);
    const next = await throwDice({ ...request, typed: faces, again: rethrow, price });
    setBusy(false);
    if (!next) return;
    setRethrowing(rethrow);
    setPaying(price);
    setTyped(faces);
    setAnswer(next);
  };

  const again = () => {
    setTyped(null);
    setAnswer(null);
  };

  const head = (
    <div className="zone-head">
      <h2>{say(roll.name)}</h2>
      <button type="button" className="vg-button" onClick={onClose}>
        {t`Retour`}
      </button>
    </div>
  );

  if (answer?.entry) {
    const price = system.gauges.find((gauge) => gauge.id === dice.rethrow?.with);
    const cost = dice.rethrow?.cost ?? 1;
    const prices = price
      ? [
          { ...price, left: valueOf(price.id) },
          ...(system.teamGauges ?? []).filter((gauge) => gauge.standsFor === price.id && teamGauges[gauge.id] >= cost).map((gauge) => ({ ...gauge, left: teamGauges[gauge.id] })),
        ]
      : [];
    return (
      <section className="roll-panel">
        {head}
        <RollResult {...answer.entry.reading} roll={answer.entry.roll} />
        {prices.map((one) => (
          <button
            key={one.id}
            type="button"
            className="vg-button main-action"
            disabled={busy || one.left < cost}
            onClick={() => void play(typed && [], true, one.id)}
          >
            {t`Relancer tous les dés (${say(one.name)} : ${one.left}, coûte ${cost})`}
          </button>
        ))}
        <button type="button" className="vg-button is-primary main-action" onClick={again}>
          {price ? t`Faire un nouveau jet` : t`Refaire ce jet`}
        </button>
      </section>
    );
  }

  if (answer?.next) {
    const { text, min, max, die } = answer.next;
    const enter = (value: number) => void play([...(typed ?? []), value], rethrowing);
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
      {prepared?.difficulty != null && <p>{difficultyText(dice, prepared.difficulty)}</p>}
      {prepared?.rules.map((rule) => (
        <p key={rule} className="vg-quiet">
          {rule}
        </p>
      ))}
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
      <Choices dice={dice} prepared={prepared} chosen={chosen} onChange={setChosen} />
      <div className="gauge-line">
        <span>{dice.score ? say(dice.score.name) : t`Score`}</span>
        <strong>{prepared && (dice.score?.signed ? signed(prepared.score) : prepared.score)}</strong>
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
