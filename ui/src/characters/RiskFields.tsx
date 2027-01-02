import { useState } from 'react';
import { t } from '../i18n';
import { NumberSteps } from './NumberSteps';
import type { DiceMethod, RiskOptions } from './types';
import { say } from './useSystem';

/** A line of the sheet that reduces the risk. */
export interface Reducer {
  id: string;
  name: string;
  /** What it does, in words. */
  detail: string;
  /** When it applies, in words, or nothing. */
  only: string;
  value: number;
}

const none: Reducer[] = [];

/** What the player chooses before the throw, in the games that have advantages or risk dice. */
export function useRisk(dice: DiceMethod | undefined, pool: number, hindered = false, reducers = none, least = 0) {
  const risk = dice?.risk;
  const [advantage, setAdvantage] = useState(hindered && dice?.advantage ? -1 : 0);
  /** Ids of the lines of the sheet that help this time. */
  const [helping, setHelping] = useState<string[]>([]);
  const [more, setMore] = useState(0);
  const helped = reducers.filter((one) => helping.includes(one.id)).reduce((sum, one) => sum + one.value, 0);
  const reduction = Math.max(0, Math.min(risk?.maxReduction ?? 0, helped + more));
  const [chosen, setChosen] = useState<number | null>(null);
  const level = chosen ?? risk?.start ?? 0;
  /** Chosen one by one, instead of a level. */
  const [count, setCount] = useState<number | null>(null);

  const diceOf = (rank: number) => Math.min(pool, Math.max(least, risk?.levels[rank]?.dice[reduction] ?? pool));
  const options: RiskOptions = { advantage, reduction, risk: risk ? Math.min(pool, Math.max(least, count ?? diceOf(level))) : 0 };

  const fields = (
    <>
      {!!dice?.advantage && (
        <div className="vg-segments" role="group" aria-label={t`Circonstances`}>
          {[t`Désavantage`, t`Aucun des deux`, t`Avantage`].map((name, index) => (
            <button key={name} type="button" className="vg-button" aria-pressed={advantage === index - 1} onClick={() => setAdvantage(index - 1)}>
              {name}
            </button>
          ))}
        </div>
      )}
      {risk &&
        reducers.map((one) => (
          <label key={one.id} className="check">
            <input
              type="checkbox"
              checked={helping.includes(one.id)}
              onChange={(event) => {
                setHelping(event.target.checked ? [...helping, one.id] : helping.filter((id) => id !== one.id));
                setMore(0);
                setCount(null);
              }}
            />
            <span>
              {t`${one.name} (réduction ${one.value})`}
              {one.only && <small>{t`Seulement pour : ${one.only}`}</small>}
              {one.detail && <small className="vg-quiet">{one.detail}</small>}
            </span>
          </label>
        ))}
      {risk && risk.maxReduction > 0 && (
        <div className="gauge-line">
          <span>{t`Réduction du risque`}</span>
          <NumberSteps
            label={t`Réduction du risque`}
            value={reduction}
            min={0}
            max={risk.maxReduction}
            onChange={(value) => {
              setMore(value - helped);
              setCount(null);
            }}
          />
        </div>
      )}
      {risk && (
        <>
          <div className="vg-segments risk-levels" role="group" aria-label={t`Prise de risque`}>
            {risk.levels.map((one, rank) => (
              <button
                key={rank}
                type="button"
                className="vg-button"
                aria-pressed={count === null && rank === level}
                onClick={() => {
                  setChosen(rank);
                  setCount(null);
                }}
              >
                {say(one.name)}
                <small>{diceOf(rank)}</small>
              </button>
            ))}
          </div>
          <div className="gauge-line">
            <span>{t`Dés de risque`}</span>
            <NumberSteps label={t`Dés de risque`} value={options.risk} min={Math.min(pool, least)} max={pool} onChange={setCount} />
          </div>
        </>
      )}
    </>
  );
  return { options, fields };
}
