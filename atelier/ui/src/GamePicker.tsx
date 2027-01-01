import { OTHER_GAME, useSystems } from './useSystems';
import { t } from './i18n';

/** Chooses the game system of a campaign. */
export function GamePicker({ value, onChange }: { value: string; onChange: (id: string) => void }) {
  const { systems, nameOf } = useSystems();
  const ids = [...new Set([...systems.map((system) => system.id), value, OTHER_GAME])];
  return (
    <label>
      {t`Jeu`}
      <select value={value} onChange={(event) => onChange(event.target.value)}>
        {ids.map((id) => (
          <option key={id} value={id}>
            {nameOf(id)}
          </option>
        ))}
      </select>
    </label>
  );
}
