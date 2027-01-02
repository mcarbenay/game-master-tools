import { useState, type FormEvent } from 'react';
import type { Send } from '../ambiance/useRemote';
import { t } from '../i18n';

interface Props {
  address: string | null;
  send: Send;
  onSaved?: () => void;
  onCancel?: () => void;
}

/** Where the workshop answers, on the network of the house. */
export function WorkshopAddress({ address: known, send, onSaved, onCancel }: Props) {
  const [address, setAddress] = useState(known ?? '');
  const save = async (event: FormEvent) => {
    event.preventDefault();
    if (await send('SetWorkshop', address)) onSaved?.();
  };

  return (
    <form className="one-line" onSubmit={(event) => void save(event)}>
      <label className="vg-field">
        {t`Adresse de l'atelier`}
        <input
          className="vg-input"
          required
          inputMode="url"
          autoCapitalize="off"
          autoCorrect="off"
          placeholder="192.168.1.20:5090"
          value={address}
          onChange={(event) => setAddress(event.target.value)}
        />
      </label>
      <button type="submit" className="vg-button">
        {t`Enregistrer`}
      </button>
      {onCancel && (
        <button type="button" className="vg-link" onClick={onCancel}>
          {t`Annuler`}
        </button>
      )}
    </form>
  );
}
