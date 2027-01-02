import { useState, type FormEvent } from 'react';
import { PinField } from './PinField';
import { t } from '../i18n';

/** All that a phone or a tablet shows until someone gives the code of the table. */
export function LockScreen() {
  const [code, setCode] = useState('');
  const [refusal, setRefusal] = useState('');
  const [busy, setBusy] = useState(false);

  const open = async (event: FormEvent) => {
    event.preventDefault();
    setBusy(true);
    setRefusal('');
    try {
      const response = await fetch('/lock/open', {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ code }),
      });
      // Once open, the table tells every screen: this one goes away by itself.
      if (!response.ok) setRefusal((response.status === 400 && (await response.text())) || t`La table n'a pas pu le faire. Réessaie.`);
    } catch {
      setRefusal(t`La table ne répond pas. Vérifie le Wi-Fi, puis réessaie.`);
    }
    setCode('');
    setBusy(false);
  };

  return (
    <main className="welcome vg">
      <img src="/emblem.svg" alt="Viginti" />
      <h1>{t`La table est verrouillée`}</h1>
      <p className="vg-quiet">{t`Entre son code pour commencer.`}</p>
      {refusal && (
        <div className="vg-notice" role="alert">
          <p>{refusal}</p>
        </div>
      )}
      <form onSubmit={(event) => void open(event)}>
        <PinField label={t`Code de la table`} value={code} autoFocus onChange={setCode} />
        <button type="submit" className="vg-button is-primary" disabled={busy}>
          {t`Ouvrir la table`}
        </button>
      </form>
    </main>
  );
}
