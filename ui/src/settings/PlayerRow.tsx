import { useState } from 'react';
import type { Remote } from '../ambiance/useRemote';
import type { Person } from '../people/types';
import { t } from '../i18n';

export function PlayerRow({ player, present, send }: { player: Person; present: boolean; send: Remote['send'] }) {
  const [asking, setAsking] = useState<'role' | 'removal' | null>(null);

  if (asking) {
    return (
      <li>
        <span>
          {asking === 'role' ? t`${player.name} devient le MJ, et tu deviens joueur ?` : t`Retirer ${player.name} ?`}
        </span>
        <button
          type="button"
          className="vg-button"
          onClick={() =>
            void send(asking === 'role' ? 'HandOver' : 'RemovePerson', player.id).then(() => setAsking(null))
          }
        >
          {asking === 'role' ? t`Passer la main` : t`Retirer`}
        </button>
        <button type="button" className="vg-link" onClick={() => setAsking(null)}>
          {t`Annuler`}
        </button>
      </li>
    );
  }

  return (
    <li>
      <span>
        {player.name} <span className={present ? 'vg-ready' : 'vg-quiet'}>{present ? t`à table` : t`absent`}</span>
      </span>
      <button
        type="button"
        className="vg-link"
        aria-label={t`Passer la main à ${player.name}`}
        onClick={() => setAsking('role')}
      >
        {t`Passer la main`}
      </button>
      <button
        type="button"
        className="vg-link"
        aria-label={t`Retirer ${player.name}`}
        onClick={() => setAsking('removal')}
      >
        {t`Retirer`}
      </button>
    </li>
  );
}
