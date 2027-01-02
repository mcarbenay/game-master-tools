import { useState } from 'react';
import type { Remote } from '../ambiance/useRemote';
import { GameSetup } from '../games/GameSetup';
import type { RoomState } from '../people/types';
import { t } from '../i18n';

const STACKS = [500, 1000, 2000, 5000];
/** In hands. */
const PACES = [0, 5, 10, 20];

interface Props {
  room: RoomState;
  remote: Remote;
  onClose: () => void;
}

export function PokerSetup(props: Props) {
  const [stack, setStack] = useState(1000);
  const [pace, setPace] = useState(10);
  return (
    <GameSetup
      {...props}
      title={t`Poker Texas Hold'em`}
      min={2}
      max={10}
      note={t`Chacun a besoin de son téléphone pour voir ses cartes. Le premier donneur est tiré au sort.`}
      onStart={(players) => void props.remote.send('StartPoker', players, stack, pace)}
    >
      <label className="vg-field">
        {t`Jetons de départ`}
        <select className="vg-input" value={stack} onChange={(event) => setStack(Number(event.target.value))}>
          {STACKS.map((chips) => (
            <option key={chips} value={chips}>
              {t`${chips}, blindes ${chips / 100} / ${chips / 50}`}
            </option>
          ))}
        </select>
      </label>
      <label className="vg-field">
        {t`Blindes`}
        <select className="vg-input" value={pace} onChange={(event) => setPace(Number(event.target.value))}>
          {PACES.map((hands) => (
            <option key={hands} value={hands}>
              {hands ? t`Doublées toutes les ${hands} mains` : t`Toujours les mêmes`}
            </option>
          ))}
        </select>
      </label>
    </GameSetup>
  );
}
