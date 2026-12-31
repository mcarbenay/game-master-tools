import { useRef, useState } from 'react';
import { exchange, type WaitingImport } from './api';
import { count } from './text';
import { reasonOf } from './uploads';

const day = new Intl.DateTimeFormat('fr', { day: 'numeric', month: 'long', year: 'numeric' });

export function ImportCampaign() {
  const picker = useRef<HTMLInputElement>(null);
  const [busy, setBusy] = useState('');
  const [waiting, setWaiting] = useState<WaitingImport | null>(null);
  const [problem, setProblem] = useState('');

  const run = async (what: string, action: () => Promise<void>) => {
    setBusy(what);
    setProblem('');
    try {
      await action();
    } catch (error) {
      setProblem(`Import impossible : ${reasonOf(error)}`);
    }
    setBusy('');
  };

  const accept = async (id: string, asCopy: boolean) => {
    const { campaignId } = await exchange.accept(id, asCopy);
    // A whole new page: what this one remembers of the replaced campaign is out of date.
    window.location.assign(`/campagnes/${campaignId}/univers`);
  };

  const receive = (file: File) =>
    run('Envoi du fichier…', async () => {
      const received = await exchange.receive(file);
      if (received.existing) setWaiting(received);
      else await accept(received.id, false);
    });

  const cancel = () => {
    if (waiting) void exchange.cancel(waiting.id).catch(() => {});
    setWaiting(null);
    setProblem('');
  };

  return (
    <section className="exchange">
      <h2>Importer une campagne</h2>
      {waiting ? (
        <div className="notice" role="alertdialog" aria-label="Campagne déjà présente">
          <p>
            « {waiting.existing?.name} » est déjà dans cet atelier. Le fichier a été exporté le{' '}
            {day.format(new Date(waiting.exportedAt))} : {count(waiting.sessions, 'session')}, {count(waiting.lore, 'fiche')},{' '}
            {count(waiting.medias, 'média')}.
          </p>
          <button disabled={busy !== ''} onClick={() => void run('Import…', () => accept(waiting.id, false))}>
            Remplacer la version d’ici
          </button>
          <button disabled={busy !== ''} onClick={() => void run('Import…', () => accept(waiting.id, true))}>
            Garder les deux
          </button>
          <button disabled={busy !== ''} onClick={cancel}>
            Annuler
          </button>
          <p className="quiet">Si tu remplaces, l’ancienne version reste dans la liste, avec la date de l’import dans son nom.</p>
        </div>
      ) : (
        <>
          <p>Choisis un fichier .campagne exporté d’un atelier.</p>
          <button disabled={busy !== ''} onClick={() => picker.current?.click()}>
            Choisir un fichier
          </button>
        </>
      )}
      <input
        ref={picker}
        type="file"
        hidden
        accept=".campagne"
        aria-label="Fichier de campagne"
        onChange={(event) => {
          const file = event.target.files?.[0];
          event.target.value = '';
          if (file) void receive(file);
        }}
      />
      {busy && <p role="status">{busy}</p>}
      {problem && <p role="alert">{problem}</p>}
    </section>
  );
}
