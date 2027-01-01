import { useState } from 'react';
import { t } from '../i18n';

interface Props {
  initial?: string;
  placeholder?: string;
  /** Offers to keep the note for the game master. */
  withSecret?: boolean;
  autoFocus?: boolean;
  onSave: (text: string, secret: boolean) => Promise<boolean>;
  onCancel?: () => void;
}

/** Writes in the journal, or corrects what was written there. */
export function NoteForm({ initial = '', placeholder, withSecret, autoFocus, onSave, onCancel }: Props) {
  const [text, setText] = useState(initial);
  const [secret, setSecret] = useState(true);
  const [busy, setBusy] = useState(false);

  const save = async (event: React.FormEvent) => {
    event.preventDefault();
    setBusy(true);
    // What was typed stays there when it could not be saved.
    if ((await onSave(text, secret)) && !onCancel) setText('');
    setBusy(false);
  };

  return (
    <form className="stack-tight" onSubmit={(event) => void save(event)}>
      <textarea
        className="vg-input"
        rows={3}
        maxLength={5000}
        aria-label={t`Note`}
        placeholder={placeholder ?? t`Qui a fait quoi, une promesse, une piste…`}
        value={text}
        autoFocus={autoFocus ?? onCancel !== undefined}
        onChange={(event) => setText(event.target.value)}
      />
      {withSecret && (
        <label className="vg-check">
          <input type="checkbox" checked={secret} onChange={(event) => setSecret(event.target.checked)} />
          {t`Pour le MJ seul`}
        </label>
      )}
      <div className="campaign-actions">
        <button type="submit" className="vg-button is-primary" disabled={busy || !text.trim()}>
          {onCancel ? t`Enregistrer` : t`Noter dans le journal`}
        </button>
        {onCancel && (
          <button type="button" className="vg-link" onClick={onCancel}>
            {t`Annuler`}
          </button>
        )}
      </div>
    </form>
  );
}
