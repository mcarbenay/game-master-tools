import { useState } from 'react';
import type { Send } from '../ambiance/useRemote';
import type { Person } from '../people/types';
import { t } from '../i18n';
import { PlayersPicker } from './PlayersPicker';
import type { PlayerRef } from './types';

interface Props {
  id: string;
  name: string;
  players: PlayerRef[];
  people: Person[];
  send: Send;
}

/** Says who plays a character, and takes it out of the team. */
export function CharacterOwners({ id, name, players, people, send }: Props) {
  const [sure, setSure] = useState(false);
  return (
    <div className="stack-tight">
      <p className="label">{t`Joué par`}</p>
      <PlayersPicker
        people={people}
        value={players.map((player) => player.id)}
        onChange={(ids) => void send('SetPlayers', id, ids)}
        label={t`Joueurs de ${name}`}
      />
      <div>
        <button
          type="button"
          className="vg-button is-danger"
          onClick={() => (sure ? void send('RemoveCharacter', id) : setSure(true))}
        >
          {sure ? t`Oui, retirer ${name} et sa fiche` : t`Retirer de l'équipe`}
        </button>
      </div>
    </div>
  );
}

export const playersText = (players: PlayerRef[]) => players.map((player) => player.name).join(', ') || t`Sans joueur`;
