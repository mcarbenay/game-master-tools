import { useState } from 'react';
import type { SetupProps } from '../games/catalog';
import { GameSetup } from '../games/GameSetup';
import { t } from '../i18n';

const TARGETS = [500, 1000, 1500, 2000];

export function BeloteSetup(props: SetupProps) {
  const [target, setTarget] = useState(1000);
  const [announces, setAnnounces] = useState(false);
  return (
    <GameSetup
      {...props}
      title={t`Belote`}
      min={4}
      max={4}
      partners
      note={t`Ceux qui se font face jouent ensemble. Chacun a besoin de son téléphone pour voir ses cartes.`}
      onStart={(players) => void props.remote.send('StartBelote', players, announces, target)}
    >
      <label className="vg-field">
        {t`Points pour gagner`}
        <select className="vg-input" value={target} onChange={(event) => setTarget(Number(event.target.value))}>
          {TARGETS.map((points) => (
            <option key={points}>{points}</option>
          ))}
        </select>
      </label>
      <label className="vg-check">
        <input type="checkbox" checked={announces} onChange={(event) => setAnnounces(event.target.checked)} />
        <span>{t`Compter les annonces : tierce, cinquante, cent et carrés`}</span>
      </label>
    </GameSetup>
  );
}
