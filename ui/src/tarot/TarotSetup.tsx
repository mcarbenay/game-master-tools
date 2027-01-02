import { useState } from 'react';
import type { Remote } from '../ambiance/useRemote';
import { GameSetup } from '../games/GameSetup';
import type { RoomState } from '../people/types';
import { t } from '../i18n';

const ROUNDS = [1, 2, 3, 5, 0];

interface Props {
  room: RoomState;
  remote: Remote;
  onClose: () => void;
}

export function TarotSetup(props: Props) {
  const [rounds, setRounds] = useState(2);
  return (
    <GameSetup
      {...props}
      title={t`Tarot`}
      min={4}
      max={5}
      note={t`À cinq, le preneur appelle un roi. Chacun a besoin de son téléphone pour voir ses cartes.`}
      onStart={(players) => void props.remote.send('StartTarot', players, rounds)}
    >
      <label className="vg-field">
        {t`Durée de la partie`}
        <select className="vg-input" value={rounds} onChange={(event) => setRounds(Number(event.target.value))}>
          {ROUNDS.map((count) => (
            <option key={count} value={count}>
              {count === 0 ? t`Sans limite` : count === 1 ? t`Chacun donne une fois` : t`Chacun donne ${count} fois`}
            </option>
          ))}
        </select>
      </label>
    </GameSetup>
  );
}
