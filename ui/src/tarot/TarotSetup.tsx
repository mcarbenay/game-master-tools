import { useState } from 'react';
import type { SetupProps } from '../games/catalog';
import { GameSetup } from '../games/GameSetup';
import { t } from '../i18n';

const ROUNDS = [1, 2, 3, 5, 0];

export function TarotSetup(props: SetupProps) {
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
