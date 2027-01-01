import { useState, type FormEvent } from 'react';
import { useLocation } from 'wouter';
import { useAttempt } from './feedback';
import { GamePicker } from './GamePicker';
import { campaigns } from './stores';
import { t } from './i18n';

export function NewCampaign({ onCancel }: { onCancel?: () => void }) {
  const [, navigate] = useLocation();
  const [name, setName] = useState('');
  const [game, setGame] = useState('ars-magica');
  const [failed, attempt] = useAttempt();

  const create = (event: FormEvent) => {
    event.preventDefault();
    if (!name.trim()) return;
    attempt(async () => {
      const campaign = await campaigns.create({ name, game });
      navigate(`/campaigns/${campaign.id}/lore`);
    });
  };

  return (
    <form onSubmit={create} className="panel new-campaign">
      <h2>{t`Nouvelle campagne`}</h2>
      <label>
        {t`Nom`}
        <input autoFocus={onCancel !== undefined} value={name} onChange={(event) => setName(event.target.value)} maxLength={200} required />
      </label>
      <GamePicker value={game} onChange={setGame} />
      <div className="actions">
        <button type="submit" className="primary">
          {t`Créer`}
        </button>
        {onCancel && (
          <button type="button" onClick={onCancel}>
            {t`Annuler`}
          </button>
        )}
      </div>
      {failed && <p role="alert">{t`Le serveur ne répond pas. Rien n’a été créé.`}</p>}
    </form>
  );
}
