import { useState } from 'react';
import { t } from '../i18n';
import { NumberSteps } from './NumberSteps';
import type { CharacterSheet, SystemPack } from './types';
import { say } from './useSystem';

interface Props {
  system: SystemPack;
  sheet: CharacterSheet;
  onTake: (damage: string, value: number) => void;
}

const MAX_DAMAGE = 99;

/** What the character can take before each wound, and a blow to take. */
export function Damage({ system, sheet, onTake }: Props) {
  const types = system.damage ?? [];
  const [typeId, setTypeId] = useState(types[0]?.id);
  const [value, setValue] = useState(0);
  const type = types.find((one) => one.id === typeId) ?? types[0];
  const reminders = sheet.reminders.map((text) => (
    <p key={text} className="vg-quiet">
      {text}
    </p>
  ));
  if (!type) return reminders;

  const nameOf = (gauge: string) => say(system.gauges.find((one) => one.id === gauge)!.name);
  const resists = sheet.resists[type.id] ?? 0;
  const wounds = type.wounds ?? [];
  const reached = wounds.findLastIndex((wound) => value > resists + wound.over);
  // Once every box of a wound is ticked, the next one takes over.
  const ticked = wounds.slice(Math.max(0, reached)).find(({ gauge }) => sheet.gauges[gauge].value < (sheet.gauges[gauge].max ?? Infinity));

  return (
    <details className="damage">
      <summary>{t`Encaisser des dommages`}</summary>
      <div className="stack-tight">
        <div className="vg-segments" role="group" aria-label={t`Type de dommages`}>
          {types.map((one) => (
            <button key={one.id} type="button" className="vg-button" aria-pressed={one === type} onClick={() => setTypeId(one.id)}>
              {say(one.name)}
            </button>
          ))}
        </div>
        {type.wounds ? (
          <ul className="thresholds">
            {wounds.map((wound, rank) => (
              <li key={wound.gauge} data-reached={rank === reached || undefined}>
                <span>{nameOf(wound.gauge)}</span>
                <strong>{t`plus de ${resists + wound.over}`}</strong>
              </li>
            ))}
          </ul>
        ) : (
          resists > 0 && (
            <div className="gauge-line">
              <span>{t`Résistance`}</span>
              <strong>{resists}</strong>
            </div>
          )
        )}
        <div className="gauge-line">
          <span>{t`Dommages subis`}</span>
          <NumberSteps label={t`Dommages subis`} value={value} min={0} max={MAX_DAMAGE} onChange={setValue} />
        </div>
        <button
          type="button"
          className="vg-button is-primary main-action"
          disabled={type.wounds ? !ticked || reached < 0 : value === 0}
          onClick={() => {
            onTake(type.id, value);
            setValue(0);
          }}
        >
          {!type.wounds ? t`Encaisser` : reached < 0 ? t`Aucune blessure` : ticked ? t`Cocher : ${nameOf(ticked.gauge)}` : t`Toutes les cases sont cochées`}
        </button>
        {reminders}
      </div>
    </details>
  );
}
