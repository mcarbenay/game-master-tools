import { useState } from 'react';
import type { Send } from '../ambiance/useRemote';
import { NumberSteps } from '../characters/NumberSteps';
import type { Counter } from '../table/types';
import { t } from '../i18n';

/** Anything to count: an alarm that rises, days that pass. */
export function TableCounters({ counters, send }: { counters: Counter[] | null; send: Send }) {
  const [name, setName] = useState('');
  return (
    <div className="stack">
      <h3>{t`Compteurs de la table`}</h3>
      {counters === null && <p className="vg-quiet">{t`Ils sont gardés avec l'équipe : lance d'abord une campagne.`}</p>}
      {counters?.map((counter) => (
        <div key={counter.id} className="card table-counter">
          <strong>{counter.name}</strong>
          <NumberSteps label={counter.name} value={counter.value} min={0} max={9999} onChange={(value) => void send('SetCounter', counter.id, value)} />
          <label className="vg-check">
            <input type="checkbox" checked={counter.shown} onChange={(event) => void send('ShowCounter', counter.id, event.target.checked)} />
            {t`Visible des joueurs`}
          </label>
          <button type="button" className="vg-button" aria-label={t`Retirer le compteur ${counter.name}`} onClick={() => void send('RemoveCounter', counter.id)}>
            {t`Retirer`}
          </button>
        </div>
      ))}
      <form
        className="input-row"
        onSubmit={(event) => {
          event.preventDefault();
          void send('AddCounter', name).then((done) => done && setName(''));
        }}
      >
        <input
          className="vg-input"
          required
          maxLength={40}
          disabled={counters === null}
          aria-label={t`Nom du nouveau compteur`}
          placeholder={t`Nouveau compteur`}
          value={name}
          onChange={(event) => setName(event.target.value)}
        />
        <button type="submit" className="vg-button" disabled={!name.trim()}>
          {t`Ajouter`}
        </button>
      </form>
    </div>
  );
}
