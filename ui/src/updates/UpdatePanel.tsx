import { useState } from 'react';
import type { UpdateStatus } from './useUpdates';
import { t } from '../i18n';

const problems = {
  unreachable: t`Impossible de joindre GitHub. Vérifie que le Pi a accès à Internet.`,
  damaged: t`Le fichier reçu est abîmé : rien n'a été installé. Réessaie.`,
  failed: t`La mise à jour n'a pas pu être installée. La version actuelle reste en place.`,
};

const steps = {
  checking: t`Recherche en cours…`,
  downloading: t`Téléchargement…`,
  installing: t`Installation…`,
  restarting: t`Redémarrage : la page revient toute seule dans un instant.`,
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
  if (!status.supported) return <p className="update">{t`Version de développement.`}</p>;

  const { step, available, problem, rolledBack } = status;

  return (
    <div className="update">
      <p>{t`Version ${status.current}`}</p>
      <div role="status">
        {step !== 'idle' ? (
          <p>{steps[step]}</p>
        ) : problem ? (
          <p>{problems[problem]}</p>
        ) : available ? (
          <p>{t`La version ${available} est disponible.`}</p>
        ) : (
          checked && <p>{t`Tu as la dernière version.`}</p>
        )}
        {step === 'idle' && rolledBack && (
          <p>{t`La version ${rolledBack} n'a pas démarré : l'ancienne a été remise.`}</p>
        )}
      </div>
      {step === 'downloading' && <progress aria-label={t`Téléchargement`} value={status.progress} />}
      {step === 'idle' && confirming && available && (
        <>
          <button
            type="button"
            onClick={() => {
              setConfirming(false);
              void install();
            }}
          >
            {t`Installer et couper le son`}
          </button>
          <button type="button" className="quiet" onClick={() => setConfirming(false)}>
            {t`Annuler`}
          </button>
        </>
      )}
      {step === 'idle' && !confirming && available && (
        <button type="button" onClick={() => setConfirming(true)}>
          {t`Mettre à jour`}
        </button>
      )}
      {step === 'idle' && !confirming && (
        <button type="button" className="quiet" onClick={() => void check().then(() => setChecked(true))}>
          {t`Chercher une mise à jour`}
        </button>
      )}
    </div>
  );
}
