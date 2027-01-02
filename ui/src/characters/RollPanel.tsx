import { useState } from 'react';
import { t } from '../i18n';
import { NumberSteps } from './NumberSteps';
import { useRisk } from './RiskFields';
import { RollResult } from './RollResult';
import type { CharacterSheet, EntrySource, Roll, RollAnswer, RollRequest, SystemPack } from './types';
import { choicesOf, rulesOf, say, signed } from './useSystem';

interface Props {
  system: SystemPack;
  sheet: CharacterSheet;
  teamGauges: Record<string, number>;
  roll: Roll;
  throwDice: (request: RollRequest) => Promise<RollAnswer | null>;
  onClose: () => void;
}

/** Faces to press. Beyond, a number is typed. */
const MAX_FACES = 20;

/** One roll, from its settings to its result, with the dice of the application or those of the table. */
export function RollPanel({ system, sheet, teamGauges, roll, throwDice, onClose }: Props) {
  const parts = roll.add.map((part) => choicesOf(system, part));
  const limits = roll.limit ? choicesOf(system, roll.limit) : null;
  const dice = system.dice[roll.dice];

  const [picks, setPicks] = useState(() => parts.map((part) => part.only?.id ?? part.groups[0].traits[0].id));
  const [limit, setLimit] = useState(() => limits?.only?.id ?? null);
  const [freeBonus, setFreeBonus] = useState(0);
  const [claimed, setClaimed] = useState(false);
  const [botchDice, setBotchDice] = useState(1);
  const [bonusDice, setBonusDice] = useState(0);
  const [allOut, setAllOut] = useState(false);
  const [typed, setTyped] = useState<number[] | null>(null);
  const [answer, setAnswer] = useState<RollAnswer | null>(null);
  /** The dice of the last result are being thrown again. */
  const [rethrowing, setRethrowing] = useState(false);
  /** The gauge that pays for it. */
  const [paying, setPaying] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);

  const valueOf = (id: string) => sheet.traits[id] ?? sheet.gauges[id]?.value ?? 0;
  const bonus = roll.bonus ? (claimed ? roll.bonus.value : 0) : freeBonus;
  const score = picks.reduce((sum, id) => sum + valueOf(id), 0) + bonus + (dice.method === 'under' ? 0 : sheet.penalty);
  const hinders = dice.advantage ? system.gauges.filter((gauge) => (gauge.hinders && sheet.gauges[gauge.id].value > 0) || sheet.gauges[gauge.id].fresh) : [];
  const rules = rulesOf(system, sheet, roll.id, picks);
  const total = (gauge: 'minRisk' | 'harder') => rules.reduce((sum, rule) => sum + (rule[gauge] ? valueOf(rule[gauge]) : 0), 0);
  const least = dice.risk ? total('minRisk') : 0;
  const harder = total('harder');
  const opposed = rules.some((rule) => (rule.advantage ?? 0) < 0);
  /** Lines of the sheet that fit what is rolled. */
  const linesOf = (source: EntrySource | null | undefined) =>
    source ? (sheet.lists[source.list] ?? []).filter((entry) => picks.includes(entry.values[source.trait])) : [];
  const source = dice.risk?.reductionFrom;
  const texts = system.lists?.find((list) => list.id === source?.list)?.fields?.filter((field) => field.type === 'text') ?? [];
  const reducers = linesOf(source).flatMap((entry) => {
    const value = Number(entry.values[source?.value ?? ''] ?? 0);
    return value > 0 ? [{ id: entry.id, name: entry.name, detail: entry.values[texts[0]?.id] ?? '', only: entry.values[source?.only ?? ''] ?? '', value }] : [];
  });
  const claims = linesOf(roll.bonus?.from).map((entry) => entry.name);
  const risk = useRisk(dice, Math.max(0, score), hinders.length > 0 || opposed, reducers, least);
  // The request is over once it is answered, and the dice may still be thrown again.
  const [needed] = useState(sheet.ask?.rollId === roll.id ? (sheet.ask.difficulty ?? null) : null);

  const play = async (faces: number[] | null, rethrow = false, price = paying) => {
    setBusy(true);
    const next = await throwDice({ rollId: roll.id, picks, limit, options: { bonus, botchDice, bonusDice, allOut, ...risk.options }, typed: faces, again: rethrow, price });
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
    const price = system.gauges.find((gauge) => gauge.id === dice.rerollWith);
    const prices = price
      ? [
          { ...price, left: valueOf(price.id) },
          ...(system.teamGauges ?? []).filter((gauge) => gauge.standsFor === price.id && teamGauges[gauge.id] > 0).map((gauge) => ({ ...gauge, left: teamGauges[gauge.id] })),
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
            disabled={busy || one.left < 1}
            onClick={() => void play(typed && [], true, one.id)}
          >
            {t`Relancer tous les dés (${say(one.name)} : ${one.left}, coûte 1)`}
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
      {needed !== null && <p>{t`Succès à obtenir : ${needed + harder}`}</p>}
      {rules
        .filter((rule) => !(rule.minRisk || rule.harder) || least > 0 || harder > 0)
        .map((rule, index) => (
          <p key={index} className="vg-quiet">
            {say(rule.name)}
          </p>
        ))}
      {least > 0 && <p>{t`Dés de risque, au moins : ${least}`}</p>}
      {harder > 0 && <p>{t`Succès à obtenir en plus : ${harder}`}</p>}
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
      {roll.bonus ? (
        <label className="check">
          <input type="checkbox" checked={claimed} onChange={(event) => setClaimed(event.target.checked)} />
          <span>
            {`${say(roll.bonus.name)} (${signed(roll.bonus.value)})`}
            {claims.length > 0 && <small className="vg-quiet">{claims.join(', ')}</small>}
          </span>
        </label>
      ) : (
        <div className="gauge-line">
          <span>{dice.method === 'pool' ? t`Dés en plus ou en moins` : t`Bonus ou malus`}</span>
          <NumberSteps label={t`Bonus`} value={freeBonus} min={-99} max={99} onChange={setFreeBonus} />
        </div>
      )}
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
      {hinders.length > 0 && <p className="vg-quiet">{t`Désavantage d'office : ${hinders.map((gauge) => say(gauge.name)).join(', ')}.`}</p>}
      {risk.fields}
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
