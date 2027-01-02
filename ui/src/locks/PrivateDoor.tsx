import { useState, type FormEvent } from 'react';
import { Icon } from '../ambiance/Icon';
import type { Send } from '../ambiance/useRemote';
import { PinField } from './PinField';
import type { LocksState } from './types';
import { t } from '../i18n';

/** A plain padlock: it does not say what it hides. Absent while no code has been chosen. */
export function PrivateDoor({ locks, send }: { locks: LocksState; send: Send }) {
  const [asking, setAsking] = useState(false);
  const [code, setCode] = useState('');
  if (!locks.privateCode) return null;

  if (locks.privateOpen) {
    return (
      <div className="private-door">
        <span className="vg-quiet">{t`Jeux privés visibles sur cette tablette`}</span>
        <button type="button" className="vg-button" onClick={() => void send('ClosePrivate')}>
          {t`Les cacher`}
        </button>
      </div>
    );
  }

  const open = async (event: FormEvent) => {
    event.preventDefault();
    setCode('');
    if (await send('OpenPrivate', code)) setAsking(false);
  };

  return (
    <form className="private-door" onSubmit={(event) => void open(event)}>
      {asking && (
        <>
          <PinField label={t`Code`} value={code} autoFocus onChange={setCode} />
          <button type="submit" className="vg-button">
            {t`Valider`}
          </button>
        </>
      )}
      <button
        type="button"
        className="vg-button"
        aria-label={t`Entrer un code`}
        aria-expanded={asking}
        onClick={() => setAsking(!asking)}
      >
        <Icon name="lock" />
      </button>
    </form>
  );
}
