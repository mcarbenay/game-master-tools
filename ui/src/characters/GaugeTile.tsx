import { t } from '../i18n';
import type { Gauge, GaugeState } from './types';
import { say, signed } from './useSystem';

interface Props {
  gauge: Gauge;
  state: GaugeState;
  onChange: (state: GaugeState) => void;
}

/** Where a gauge stands, in a word. */
export function gaugeText(gauge: Gauge, { value, max, counts }: GaugeState) {
  const levels = gauge.levels ?? [];
  const current = levels[value];
  if (gauge.type === 'levels') return current ? `${say(current.name)}${current.penalty ? ` ${signed(current.penalty)}` : ''}` : '';
  if (gauge.type !== 'wounds') return max ? `${value} / ${max}` : `${value}`;
  const wounded = levels.some((_, index) => counts?.[index]);
  const penalty = levels.reduce((sum, level, index) => sum + level.penalty * (counts?.[index] ?? 0), 0);
  return penalty ? signed(penalty) : wounded ? t`Blessé` : t`Aucune`;
}

/** What goes up and down during the game: health, fatigue, luck… */
export function GaugeTile({ gauge, state, onChange }: Props) {
  const name = say(gauge.name);
  const { value, max, counts } = state;
  const levels = gauge.levels ?? [];

  const wound = (index: number, change: number) =>
    onChange({ ...state, counts: levels.map((_, i) => Math.max(0, (counts?.[i] ?? 0) + (i === index ? change : 0))) });

  return (
    <div className={gauge.type === 'points' ? 'vg-gauge' : 'vg-gauge is-wide'} role="group" aria-label={name}>
      <div className="vg-gauge-head">
        <span>{name}</span>
        <span>{gaugeText(gauge, state)}</span>
      </div>
      {gauge.type === 'levels' && (
        <div className="vg-gauge-row">
          {levels.map((level, index) => (
            <button
              key={index}
              type="button"
              className="vg-degree"
              aria-pressed={index === value}
              aria-label={say(level.name)}
              title={say(level.name)}
              onClick={() => onChange({ ...state, value: index })}
            >
              {level.penalty ? signed(level.penalty) : say(level.name).slice(0, 3)}
            </button>
          ))}
        </div>
      )}
      {gauge.type === 'wounds' &&
        levels.map((level, index) => (
          <div key={index} className="gauge-line">
            <span>
              {say(level.name)} <span className="vg-quiet">{signed(level.penalty)}</span>
            </span>
            <span className="steps">
              <button
                type="button"
                className="vg-button is-icon"
                aria-label={t`${say(level.name)}, moins`}
                disabled={!counts?.[index]}
                onClick={() => wound(index, -1)}
              >
                −
              </button>
              <strong>{counts?.[index] ?? 0}</strong>
              <button
                type="button"
                className="vg-button is-icon"
                aria-label={t`${say(level.name)}, plus`}
                onClick={() => wound(index, 1)}
              >
                +
              </button>
            </span>
          </div>
        ))}
      {(gauge.type === 'points' || gauge.type === 'boxes') && (
        <div className="vg-gauge-row">
          <button
            type="button"
            className="vg-step"
            aria-label={t`${name}, moins`}
            disabled={value <= 0}
            onClick={() => onChange({ ...state, value: value - 1 })}
          >
            −
          </button>
          {gauge.type === 'points' ? (
            <strong>{value}</strong>
          ) : (
            <span className="boxes" aria-hidden="true">
              {Array.from({ length: max ?? 0 }, (_, index) => (
                <i key={index} data-ticked={index < value} />
              ))}
            </span>
          )}
          <button
            type="button"
            className="vg-step"
            aria-label={t`${name}, plus`}
            disabled={value >= (max ?? Infinity)}
            onClick={() => onChange({ ...state, value: value + 1 })}
          >
            +
          </button>
        </div>
      )}
      {state.fresh && (
        <div className="gauge-line">
          <span className="vg-quiet">{t`Désavantage jusqu'à la fin de ta prochaine narration`}</span>
          <button type="button" className="vg-button" onClick={() => onChange({ ...state, fresh: false })}>
            {t`C'est fini`}
          </button>
        </div>
      )}
    </div>
  );
}
