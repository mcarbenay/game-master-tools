import { useState, type FormEvent } from 'react';
import type { Send } from '../ambiance/useRemote';
import { PinField } from './PinField';
import type { LocksState } from './types';
import { t } from '../i18n';

/** The two codes of the table. Each one is optional. */
export function CodeSettings({ locks, send }: { locks: LocksState; send: Send }) {
  return (
    <section aria-labelledby="codes">
      <h2 id="codes">{t`Codes`}</h2>
      <CodeRow
        title={t`Code de la table`}
        about={t`Demandé à chaque démarrage de la table. N'importe quel appareil de la maison peut alors le donner.`}
        chosen={locks.tableCode}
        onSave={(current, next) => send('SetTableCode', current, next)}
      />
      {locks.tableCode && (
        <div>
          <button type="button" className="vg-button" onClick={() => void send('LockTable')}>
            {t`Verrouiller la table`}
          </button>
        </div>
      )}
      <CodeRow
        title={t`Code du contenu privé`}
        about={t`Il montre les jeux privés sur la tablette où il est donné, pendant 15 minutes. Sans code, ils restent cachés.`}
        chosen={locks.privateCode}
        onSave={(current, next) => send('SetPrivateCode', current, next)}
      />
      {(locks.tableCode || locks.privateCode) && (
        <p className="vg-quiet">{t`Code oublié ? Crée sur le Pi un fichier ${'~/game-master-tools/reset-codes'}, puis redémarre-le : les deux codes sont effacés.`}</p>
      )}
    </section>
  );
}

interface RowProps {
  title: string;
  about: string;
  chosen: boolean;
  /** An empty "next" removes the code. */
  onSave: (current: string, next: string) => Promise<boolean>;
}

function CodeRow({ title, about, chosen, onSave }: RowProps) {
  const [action, setAction] = useState<'change' | 'remove' | null>(null);
  const [current, setCurrent] = useState('');
  const [next, setNext] = useState('');
  const [again, setAgain] = useState('');
  const [different, setDifferent] = useState(false);

  const toggle = (wanted: typeof action) => {
    setAction(wanted === action ? null : wanted);
    setCurrent('');
    setNext('');
    setAgain('');
    setDifferent(false);
  };

  const save = async (event: FormEvent) => {
    event.preventDefault();
    const changing = action === 'change';
    setDifferent(changing && next !== again);
    if (changing && next !== again) return;
    if (await onSave(current, changing ? next : '')) toggle(null);
  };

  return (
    <div className="code-row">
      <h3>{title}</h3>
      <p className="vg-quiet">{about}</p>
      <div className="campaign-actions">
        <span>{chosen ? t`Un code est choisi` : t`Aucun code`}</span>
        <button type="button" className="vg-button" aria-expanded={action === 'change'} onClick={() => toggle('change')}>
          {chosen ? t`Changer` : t`Choisir un code`}
        </button>
        {chosen && (
          <button type="button" className="vg-button" aria-expanded={action === 'remove'} onClick={() => toggle('remove')}>
            {t`Retirer le code`}
          </button>
        )}
      </div>
      {action && (
        <form onSubmit={(event) => void save(event)}>
          {chosen && <PinField label={t`Code actuel`} value={current} autoFocus onChange={setCurrent} />}
          {action === 'change' && (
            <>
              <PinField label={t`Nouveau code (4 à 8 chiffres)`} value={next} autoFocus={!chosen} onChange={setNext} />
              <PinField label={t`Le même, encore une fois`} value={again} onChange={setAgain} />
            </>
          )}
          {different && (
            <div className="vg-notice" role="alert">
              <p>{t`Les deux codes ne sont pas les mêmes.`}</p>
            </div>
          )}
          <div className="campaign-actions">
            <button type="submit" className="vg-button is-primary">
              {action === 'remove' ? t`Retirer le code` : t`Enregistrer`}
            </button>
            <button type="button" className="vg-link" onClick={() => toggle(null)}>
              {t`Annuler`}
            </button>
          </div>
        </form>
      )}
    </div>
  );
}
