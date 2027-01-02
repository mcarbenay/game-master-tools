import { useState } from 'react';
import { t } from '../i18n';
import { NumberSteps } from './NumberSteps';
import type { CharacterSheet, DamageType, SystemPack } from './types';
import { ruleHolds, say } from './useSystem';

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
  // Those that touch no roll of this character are only good to know.
  const reminders = (system.rules ?? []).filter((rule) => !rule.for && ruleHolds(rule, sheet));
  if (!type) return null;

  const nameOf = (gauge: string) => say(system.gauges.find((one) => one.id === gauge)!.name);
  const resists = resistance(type, sheet);
  const reached = type.wounds.findLastIndex((wound) => value > resists + wound.over);
  // Once every box of a wound is ticked, the next one takes over.
  const ticked = type.wounds.slice(Math.max(0, reached)).find(({ gauge }) => sheet.gauges[gauge].value < (sheet.gauges[gauge].max ?? Infinity));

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
        <ul className="thresholds">
          {type.wounds.map((wound, rank) => (
            <li key={wound.gauge} data-reached={rank === reached || undefined}>
              <span>{nameOf(wound.gauge)}</span>
              <strong>{t`plus de ${resists + wound.over}`}</strong>
            </li>
          ))}
        </ul>
        <div className="gauge-line">
          <span>{t`Dommages subis`}</span>
          <NumberSteps label={t`Dommages subis`} value={value} min={0} max={MAX_DAMAGE} onChange={setValue} />
        </div>
        <button
          type="button"
          className="vg-button is-primary main-action"
          disabled={reached < 0 || !ticked}
          onClick={() => {
            onTake(type.id, value);
            setValue(0);
          }}
        >
          {reached < 0 ? t`Aucune blessure` : ticked ? t`Cocher : ${nameOf(ticked.gauge)}` : t`Toutes les cases sont cochées`}
        </button>
        {reminders.map((rule, index) => (
          <p key={index} className="vg-quiet">
            {say(rule.name)}
          </p>
        ))}
      </div>
    </details>
  );
}

const resistance = (type: DamageType, sheet: CharacterSheet) => type.add.reduce((sum, id) => sum + (sheet.traits[id] ?? 0), 0);
