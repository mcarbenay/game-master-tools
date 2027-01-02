import { useState } from 'react';
import { t } from '../i18n';
import { NumberSteps } from './NumberSteps';
import type { DiceMethod, RiskOptions } from './types';
import { say } from './useSystem';

/** What the player chooses before the throw, in the games that have advantages or risk dice. */
export function useRisk(dice: DiceMethod | undefined, pool: number, hindered = false) {
  const risk = dice?.risk;
  const [advantage, setAdvantage] = useState(hindered && dice?.advantage ? -1 : 0);
  const [reduction, setReduction] = useState(0);
  const [chosen, setChosen] = useState<number | null>(null);
  const level = chosen ?? risk?.start ?? 0;
  /** Chosen one by one, instead of a level. */
  const [count, setCount] = useState<number | null>(null);

  const diceOf = (rank: number) => Math.min(pool, risk?.levels[rank]?.dice[reduction] ?? pool);
  const options: RiskOptions = { advantage, reduction, risk: risk ? Math.min(pool, count ?? diceOf(level)) : 0 };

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
      {risk && risk.maxReduction > 0 && (
        <div className="gauge-line">
          <span>{t`Réduction du risque`}</span>
          <NumberSteps
            label={t`Réduction du risque`}
            value={reduction}
            min={0}
            max={risk.maxReduction}
            onChange={(value) => {
              setReduction(value);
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
            <NumberSteps label={t`Dés de risque`} value={options.risk} min={0} max={pool} onChange={setCount} />
          </div>
        </>
      )}
    </>
  );
  return { options, fields };
}
