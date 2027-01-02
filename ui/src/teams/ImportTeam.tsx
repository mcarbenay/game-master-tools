import { useRef, useState } from 'react';
import { locale, t } from '../i18n';
import { importTeam } from './api';

const moment = new Intl.DateTimeFormat(locale, { dateStyle: 'long', timeStyle: 'short' });

/** Brings a team from a file. When it is already here, the game master chooses which one stays. */
export function ImportTeam() {
  const picker = useRef<HTMLInputElement>(null);
  const [busy, setBusy] = useState(false);
  const [done, setDone] = useState('');
  const [problem, setProblem] = useState('');
  const [conflict, setConflict] = useState<{ file: File; name: string; updatedAt: string; known: string } | null>(null);

  const receive = async (file: File, replace: boolean) => {
    setBusy(true);
    setDone('');
    setProblem('');
    setConflict(null);
    try {
      const { name, updatedAt, known } = await importTeam(file, replace);
      if (known) setConflict({ file, name, updatedAt, known });
      else setDone(t`« ${name} » est sur la table.`);
    } catch (error) {
      setProblem(error instanceof Error ? error.message : '');
    }
    setBusy(false);
  };

  return (
    <div className="import-team">
      <button type="button" className="vg-link" disabled={busy} onClick={() => picker.current?.click()}>
        {t`Importer une équipe`}
      </button>
      <input
        ref={picker}
        type="file"
        hidden
        aria-label={t`Fichier de l'équipe`}
        onChange={(event) => {
          const file = event.target.files?.[0];
          event.target.value = '';
          if (file) void receive(file, false);
        }}
      />
      {conflict && (
        <div role="alert">
          <p>
            {t`« ${conflict.name} » est déjà sur la table, modifiée le ${moment.format(new Date(conflict.known))}. Le fichier date du ${moment.format(new Date(conflict.updatedAt))}.`}
          </p>
          <button type="button" className="vg-button is-danger" onClick={() => void receive(conflict.file, true)}>
            {t`Prendre celle du fichier`}
          </button>
          <button type="button" className="vg-button" onClick={() => setConflict(null)}>
            {t`Garder celle de la table`}
          </button>
        </div>
      )}
      {done && (
        <p className="vg-ready" role="status">
          {done}
        </p>
      )}
      {problem && (
        <p className="vg-alert" role="alert">
          {problem}
        </p>
      )}
    </div>
  );
}
