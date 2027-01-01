import { useState } from 'react';
import type { Ask } from '../ambiance/useRemote';
import type { Person } from '../people/types';
import { t } from '../i18n';
import { addTeamMedia } from './api';
import { FirstMedias, useFirstMedias } from './FirstMedias';
import { PlayersPicker } from './PlayersPicker';

/** The game master adds someone to the team, played by anyone or by nobody yet. */
export function AddCharacter({ teamId, people, ask }: { teamId: string; people: Person[]; ask: Ask }) {
  const [open, setOpen] = useState(false);
  const [name, setName] = useState('');
  const [files, setFiles] = useState<File[]>([]);
  const firstMedias = useFirstMedias();
  const [players, setPlayers] = useState<string[]>([]);

  if (!open) {
    return (
      <div>
        <button type="button" className="vg-button" onClick={() => setOpen(true)}>
          {t`Ajouter un personnage`}
        </button>
        {firstMedias.problem && (
          <p className="notice" role="alert">
            {firstMedias.problem}
          </p>
        )}
      </div>
    );
  }

  const add = async (event: React.FormEvent) => {
    event.preventDefault();
    const id = await ask<string>('AddCharacter', teamId, name, players);
    if (!id) return;
    setName('');
    setPlayers([]);
    setFiles([]);
    setOpen(false);
    await firstMedias.sendAll(files, (file) => addTeamMedia(teamId, id, file));
  };

  return (
    <form className="card" onSubmit={(event) => void add(event)}>
      <label className="vg-field">
        {t`Nom du personnage`}
        <input className="vg-input" required maxLength={60} autoFocus value={name} onChange={(event) => setName(event.target.value)} />
      </label>
      <p className="label">{t`Joué par`}</p>
      <PlayersPicker people={people} value={players} onChange={setPlayers} label={t`Joué par`} />
      <FirstMedias files={files} onChange={setFiles} />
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
