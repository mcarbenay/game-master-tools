import { t } from '../i18n';
import { NumberSteps } from './NumberSteps';
import type { SystemPack } from './types';
import { say } from './useSystem';

interface Props {
  system: SystemPack;
  values: Record<string, number>;
  onChange: (gauge: string, change: number) => void;
}

const MAX_POINTS = 999;

/** What the whole team shares, such as the points of its plan. */
export function TeamGauges({ system, values, onChange }: Props) {
  return (system.teamGauges ?? []).map((gauge) => {
    const value = values[gauge.id] ?? 0;
    return (
      <div key={gauge.id} className="gauge-line team-gauge">
        <span>
          {say(gauge.name)}
          <small className="vg-quiet">{t`Commune à l'équipe`}</small>
        </span>
        <NumberSteps label={say(gauge.name)} value={value} min={0} max={MAX_POINTS} onChange={(next) => onChange(gauge.id, next - value)} />
      </div>
    );
  });
}
