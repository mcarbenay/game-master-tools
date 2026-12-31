import { useState } from 'react';
import type { Remote } from '../ambiance/useRemote';
import type { Person } from '../people/types';

export function PlayerRow({ player, present, send }: { player: Person; present: boolean; send: Remote['send'] }) {
  const [asking, setAsking] = useState<'role' | 'removal' | null>(null);

  if (asking) {
    return (
      <li>
        <span>
          {asking === 'role' ? `${player.name} devient le MJ, et tu deviens joueur ?` : `Retirer ${player.name} ?`}
        </span>
        <button
          type="button"
          className="vg-button"
          onClick={() =>
            void send(asking === 'role' ? 'HandOver' : 'RemovePerson', player.id).then(() => setAsking(null))
          }
        >
          {asking === 'role' ? 'Passer la main' : 'Retirer'}
        </button>
        <button type="button" className="vg-link" onClick={() => setAsking(null)}>
          Annuler
        </button>
      </li>
    );
  }

  return (
    <li>
      <span>
        {player.name} <span className={present ? 'vg-ready' : 'vg-quiet'}>{present ? 'à table' : 'absent'}</span>
      </span>
      <button
        type="button"
        className="vg-link"
        aria-label={`Passer la main à ${player.name}`}
        onClick={() => setAsking('role')}
      >
        Passer la main
      </button>
      <button
        type="button"
        className="vg-link"
        aria-label={`Retirer ${player.name}`}
        onClick={() => setAsking('removal')}
      >
        Retirer
      </button>
    </li>
  );
}
