import { useState } from 'react';
import type { Versioned } from './api';
import { useStore, type DocumentStore, type Entry, type SaveStatus } from './documentStore';
import { t } from './i18n';

const STATUS: [SaveStatus[], string][] = [
  [['conflict', 'deleted', 'refused'], t`Pas enregistré`],
  [['offline'], t`Serveur injoignable, nouvel essai dans quelques secondes`],
  [['unnamed'], t`Pas enregistré : il manque un nom`],
  [['pending', 'saving'], t`Enregistrement…`],
];

export function SaveStatusLine({ entries }: { entries: Entry<Versioned>[] }) {
  const found = STATUS.find(([statuses]) => entries.some((entry) => statuses.includes(entry.status)));
  const isProblem = found !== undefined && !found[0].includes('pending');
  return (
    <span role="status" className={isProblem ? 'save-status problem' : 'save-status'}>
      {found ? found[1] : t`Enregistré`}
    </span>
  );
}

/** Explains why a document is not saved, when the person has something to decide. */
export function SaveProblem<T extends Versioned>({ store, entry }: { store: DocumentStore<T>; entry: Entry<T> }) {
  const { id } = entry.document;
  const [failed, attempt] = useAttempt();
  if (entry.status === 'conflict') {
    return (
      <div role="alert" className="notice">
        <p>{t`Cette page a été modifiée ailleurs pendant que tu écrivais. Quelle version garder ?`}</p>
        <button onClick={() => store.keepMine(id)}>{t`Garder la mienne`}</button>
        <button onClick={() => store.takeTheirs(id)}>{t`Prendre l’autre`}</button>
      </div>
    );
  }
  if (entry.status === 'deleted') {
    return (
      <div role="alert" className="notice">
        <p>{t`Cette page a été supprimée ailleurs. Ton texte est encore ici.`}</p>
        <button onClick={() => attempt(() => store.bringBack(id))}>{t`La remettre`}</button>
        {failed && <p>{t`Le serveur ne répond pas. Réessaie.`}</p>}
      </div>
    );
  }
  if (entry.status === 'refused') {
    return (
      <div role="alert" className="notice">
        <p>{t`Le serveur refuse ce texte, sans doute trop long. Raccourcis-le ou répartis-le sur plusieurs pages.`}</p>
      </div>
    );
  }
  return null;
}

export function UndoRemoval<T extends Versioned>({ store }: { store: DocumentStore<T> }) {
  const { undoable } = useStore(store);
  const [failed, attempt] = useAttempt();
  if (!undoable) return null;
  return (
    <div role="status" className="toast">
      <span>{failed ? t`Le serveur ne répond pas. Réessaie.` : t`Supprimé : ${undoable.name}`}</span>
      <button onClick={() => attempt(() => store.undoRemoval())}>{t`Annuler la suppression`}</button>
      <button onClick={() => store.forgetRemoval()}>{t`Fermer`}</button>
    </div>
  );
}

/** Runs a request and remembers whether it failed. */
export function useAttempt(): [boolean, (action: () => Promise<unknown>) => void] {
  const [failed, setFailed] = useState(false);
  return [
    failed,
    (action) => {
      setFailed(false);
      action().catch(() => setFailed(true));
    },
  ];
}
