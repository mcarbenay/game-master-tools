import { useState } from 'react';
import type { Ask } from '../ambiance/useRemote';
import { say } from '../characters/useSystem';
import type { Person } from '../people/types';
import { t } from '../i18n';
import { addTeamMedia } from './api';
import { FirstMedias, useFirstMedias } from './FirstMedias';
import { PlayersPicker } from './PlayersPicker';
import type { TeamSummary } from './types';

interface Props {
  open: boolean;
  team: TeamSummary;
  people: Person[];
  ask: Ask;
  onClose: () => void;
  onAdded?: (id: string) => void;
}

/** The game master adds someone to the team, played by anyone or by nobody yet. */
export function AddCharacter({ open, team, people, ask, onClose, onAdded }: Props) {
  const [name, setName] = useState('');
  const [role, setRole] = useState('');
  const [group, setGroup] = useState('');
  const [files, setFiles] = useState<File[]>([]);
  const firstMedias = useFirstMedias();
  const [players, setPlayers] = useState<string[]>([]);

  if (!open) {
    return firstMedias.problem ? (
      <p className="notice" role="alert">
        {firstMedias.problem}
      </p>
    ) : null;
  }

  const add = async (event: React.FormEvent) => {
    event.preventDefault();
    const id = await ask<string>('AddCharacter', team.id, name, role, group || null, players);
    if (!id) return;
    setName('');
    setRole('');
    setPlayers([]);
    setFiles([]);
    onClose();
    onAdded?.(id);
    await firstMedias.sendAll(files, (file) => addTeamMedia(team.id, id, file));
  };

  return (
    <form className="card add-character" onSubmit={(event) => void add(event)}>
      <div className="fields-row">
        <label className="vg-field">
          {t`Nom du personnage`}
          <input className="vg-input" required maxLength={60} autoFocus value={name} onChange={(event) => setName(event.target.value)} />
        </label>
        <label className="vg-field">
          {t`Rôle, en quelques mots`}
          <input className="vg-input" maxLength={60} value={role} onChange={(event) => setRole(event.target.value)} />
        </label>
        {team.groups.length > 0 && <GroupField team={team} value={group} onChange={setGroup} />}
      </div>
      <p className="label">{t`Joué par`}</p>
      <PlayersPicker people={people} value={players} onChange={setPlayers} label={t`Joué par`} />
      <FirstMedias files={files} onChange={setFiles} />
      <div className="actions">
        <button type="submit" className="vg-button is-primary">
          {t`Ajouter`}
        </button>
        <button type="button" className="vg-link" onClick={onClose}>
          {t`Annuler`}
        </button>
      </div>
    </form>
  );
}

/** @param value Empty for none. */
export const GroupField = ({ team, value, onChange }: { team: TeamSummary; value: string; onChange: (id: string) => void }) => (
  <label className="vg-field">
    {t`Groupe`}
    <select className="vg-input" value={value} onChange={(event) => onChange(event.target.value)}>
      <option value="">{t`Sans groupe`}</option>
      {team.groups.map(({ id, name }) => (
        <option key={id} value={id}>
          {say(name)}
        </option>
      ))}
    </select>
  </label>
);
