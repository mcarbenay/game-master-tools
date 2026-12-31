import { useState } from 'react';
import type { UpdateStatus } from './useUpdates';

const problems = {
  unreachable: 'Impossible de joindre GitHub. Vérifie que le Pi a accès à Internet.',
  damaged: "Le fichier reçu est abîmé : rien n'a été installé. Réessaie.",
  failed: "La mise à jour n'a pas pu être installée. La version actuelle reste en place.",
};

const steps = {
  checking: 'Recherche en cours…',
  downloading: 'Téléchargement…',
  installing: 'Installation…',
  restarting: 'Redémarrage : la page revient toute seule dans un instant.',
};

interface Props {
  status: UpdateStatus | null;
  check: () => Promise<void>;
  install: () => Promise<void>;
}

export function UpdatePanel({ status, check, install }: Props) {
  const [confirming, setConfirming] = useState(false);
  const [checked, setChecked] = useState(false);

  if (!status) return null;
  if (!status.supported) return <p className="update">Version de développement.</p>;

  const { step, available, problem, rolledBack } = status;

  return (
    <div className="update">
      <p>Version {status.current}</p>
      <div role="status">
        {step !== 'idle' ? (
          <p>{steps[step]}</p>
        ) : problem ? (
          <p>{problems[problem]}</p>
        ) : available ? (
          <p>La version {available} est disponible.</p>
        ) : (
          checked && <p>Tu as la dernière version.</p>
        )}
        {step === 'idle' && rolledBack && (
          <p>La version {rolledBack} n'a pas démarré : l'ancienne a été remise.</p>
        )}
      </div>
      {step === 'downloading' && <progress aria-label="Téléchargement" value={status.progress} />}
      {step === 'idle' && confirming && available && (
        <>
          <button
            type="button"
            onClick={() => {
              setConfirming(false);
              void install();
            }}
          >
            Installer et couper le son
          </button>
          <button type="button" className="quiet" onClick={() => setConfirming(false)}>
            Annuler
          </button>
        </>
      )}
      {step === 'idle' && !confirming && available && (
        <button type="button" onClick={() => setConfirming(true)}>
          Mettre à jour
        </button>
      )}
      {step === 'idle' && !confirming && (
        <button type="button" className="quiet" onClick={() => void check().then(() => setChecked(true))}>
          Chercher une mise à jour
        </button>
      )}
    </div>
  );
}
