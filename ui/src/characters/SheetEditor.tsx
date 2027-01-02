import { useEffect, useState } from 'react';
import { t } from '../i18n';
import { NumberSteps } from './NumberSteps';
import { SheetLists, type ListActions } from './SheetLists';
import type { CharacterSheet, GaugeState, SystemPack } from './types';
import { say } from './useSystem';

/** What can be changed on a sheet, by its player or by the game master. */
export interface SheetActions extends ListActions {
  rename: (name: string) => void;
  setTrait: (id: string, value: number) => void;
  setGauge: (id: string, state: GaugeState) => void;
}

interface Props {
  system: SystemPack;
  sheet: CharacterSheet;
  actions: SheetActions;
}

/** The values that change rarely: name, characteristics, skills, size of the gauges. */
export function SheetEditor({ system, sheet, actions }: Props) {
  const [name, setName] = useState(sheet.name);
  useEffect(() => setName(sheet.name), [sheet.name]);
  const sized = system.gauges.filter((gauge) => gauge.type === 'points' || gauge.type === 'boxes');

  return (
    <div className="sheet-editor">
      <label className="vg-field">
        {t`Nom du personnage`}
        <input
          className="vg-input"
          value={name}
          maxLength={60}
          onChange={(event) => setName(event.target.value)}
          onBlur={() => name !== sheet.name && actions.rename(name)}
          onKeyDown={(event) => event.key === 'Enter' && event.currentTarget.blur()}
        />
      </label>
      {system.traits.map((group, index) => (
        <details key={group.id} open={index === 0}>
          <summary>{say(group.name)}</summary>
          {group.traits.map((trait) => (
            <div key={trait.id} className="gauge-line">
              <span>{say(trait.name)}</span>
              <NumberSteps
                label={say(trait.name)}
                value={sheet.traits[trait.id]}
                min={group.min}
                max={group.max}
                onChange={(value) => actions.setTrait(trait.id, value)}
              />
            </div>
          ))}
        </details>
      ))}
      <SheetLists system={system} sheet={sheet} actions={actions} />
      {sized.length > 0 && (
        <details>
          <summary>{t`Maximum des jauges`}</summary>
          {sized.map((gauge) => {
            const state = sheet.gauges[gauge.id];
            return (
              <div key={gauge.id} className="gauge-line">
                <span>{say(gauge.name)}</span>
                <NumberSteps
                  label={t`${say(gauge.name)}, maximum`}
                  value={state.max ?? 1}
                  min={1}
                  max={999}
                  onChange={(max) => actions.setGauge(gauge.id, { ...state, max })}
                />
              </div>
            );
          })}
        </details>
      )}
    </div>
  );
}
