import type { Person } from '../people/types';
import { t } from '../i18n';

interface Props {
  people: Person[];
  value: string[];
  onChange: (ids: string[]) => void;
  label: string;
}

/** Who plays a character: nobody, someone, or several people. */
export function PlayersPicker({ people, value, onChange, label }: Props) {
  const players = people.filter((person) => !person.gameMaster);
  if (players.length === 0) return <p className="vg-quiet">{t`Les joueurs apparaîtront ici après leur première connexion.`}</p>;
  return (
    <div className="vg-group" role="group" aria-label={label}>
      {players.map(({ id, name }) => (
        <button
          key={id}
          type="button"
          className="vg-button"
          aria-pressed={value.includes(id)}
          onClick={() => onChange(value.includes(id) ? value.filter((one) => one !== id) : [...value, id])}
        >
          {name}
        </button>
      ))}
    </div>
  );
}
