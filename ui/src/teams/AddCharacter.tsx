import { useState } from 'react';
import type { Send } from '../ambiance/useRemote';
import type { Person } from '../people/types';
import { t } from '../i18n';
import { PlayersPicker } from './PlayersPicker';

/** The game master adds someone to the team, played by anyone or by nobody yet. */
export function AddCharacter({ teamId, people, send }: { teamId: string; people: Person[]; send: Send }) {
  const [open, setOpen] = useState(false);
  const [name, setName] = useState('');
  const [players, setPlayers] = useState<string[]>([]);

  if (!open) {
    return (
      <div>
        <button type="button" className="vg-button" onClick={() => setOpen(true)}>
          {t`Ajouter un personnage`}
        </button>
      </div>
    );
  }

  const add = async (event: React.FormEvent) => {
    event.preventDefault();
    if (!(await send('AddCharacter', teamId, name, players))) return;
    setName('');
    setPlayers([]);
    setOpen(false);
  };

  return (
    <form className="card" onSubmit={(event) => void add(event)}>
      <label className="vg-field">
        {t`Nom du personnage`}
        <input className="vg-input" required maxLength={60} autoFocus value={name} onChange={(event) => setName(event.target.value)} />
      </label>
      <p className="label">{t`Joué par`}</p>
      <PlayersPicker people={people} value={players} onChange={setPlayers} label={t`Joué par`} />
      <div className="campaign-actions">
        <button type="submit" className="vg-button is-primary">
          {t`Ajouter`}
        </button>
        <button type="button" className="vg-link" onClick={() => setOpen(false)}>
          {t`Annuler`}
        </button>
      </div>
    </form>
  );
}
