import { useState } from 'react';
import type { Remote } from '../ambiance/useRemote';
import { GameSetup } from '../games/GameSetup';
import type { RoomState } from '../people/types';
import { t } from '../i18n';

interface Props {
  room: RoomState;
  remote: Remote;
  onClose: () => void;
}

export function HorseSetup(props: Props) {
  const [count, setCount] = useState(2);
  const [quick, setQuick] = useState(true);
  return (
    <GameSetup
      {...props}
      title={t`Petits chevaux`}
      min={2}
      max={4}
      note={t`À quatre, compte environ un quart d'heure avec deux chevaux et l'échelle rapide, et plus d'une heure avec quatre chevaux et l'échelle classique.`}
      onStart={(players) => void props.remote.send('StartHorses', players, count, quick)}
    >
      <label className="vg-field">
        {t`Chevaux par joueur`}
        <select className="vg-input" value={count} onChange={(event) => setCount(Number(event.target.value))}>
          {[1, 2, 3, 4].map((horses) => (
            <option key={horses}>{horses}</option>
          ))}
        </select>
      </label>
      <label className="vg-field">
        {t`Échelle`}
        <select className="vg-input" value={String(quick)} onChange={(event) => setQuick(event.target.value === 'true')}>
          <option value="true">{t`Rapide : on avance du nombre du dé`}</option>
          <option value="false">{t`Classique : 1, 2, 3, 4, 5, 6, puis encore 6`}</option>
        </select>
      </label>
    </GameSetup>
  );
}
