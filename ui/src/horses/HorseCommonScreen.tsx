import { useState } from 'react';
import { DiceLane } from '../dice/DiceLane';
import { FlatDie } from '../dice/FlatDie';
import { useDiceStage } from '../dice/useDiceStage';
import { HorseBoard } from './HorseBoard';
import { HOME, lastLine, nameIn, type HorseState } from './types';
import { useRide } from './useRide';
import { t } from '../i18n';

interface Props {
  horses: HorseState;
  joinAddress: string;
  onClick: () => void;
}

/** The board on one side, the die and the riders on the other. */
export function HorseCommonScreen({ horses, joinAddress, onClick }: Props) {
  const { turnId, throws, last, winnerId } = horses;
  // A television that slept may lose what it drew: the die starts over, then stays flat.
  const [failures, setFailures] = useState(0);
  const flat = failures >= 3;
  /** The last throw that has stopped rolling here. */
  const [seen, setSeen] = useState(throws);
  const rolling = !flat && throws > seen;
  const { seats, riding } = useRide(horses, rolling);
  const still = !rolling && !riding;
  const shownTurn = still ? turnId : last!.playerId;

  return (
    <main className="horse-common vg vg-screen" onClick={onClick}>
      <HorseBoard seats={seats} turnId={shownTurn} moves={still ? horses.moves : []} />
      <section>
        <h1 className="vg-name">{still && winnerId ? t`${nameIn(horses, winnerId)} gagne la partie !` : t`À ${nameIn(horses, shownTurn)} de jouer`}</h1>
        <Tray key={failures} face={last?.face ?? null} throws={throws} still={!rolling} flat={flat} onSettled={setSeen} onFailure={() => setFailures((count) => count + 1)} />
        <p role="status">{(still && lastLine(horses)) || '\u00a0'}</p>
        <ul className="horse-riders">
          {seats.map((seat) => (
            <li key={seat.id} className={`horse-${seat.corner}`} aria-current={seat.id === shownTurn || undefined}>
              <span>{seat.name}</span>
              <span className="vg-quiet">{t`${seat.horses.filter((place) => place === HOME).length} sur ${seat.horses.length} au centre`}</span>
            </li>
          ))}
        </ul>
        <p className="vg-quiet">{joinAddress.replace(/^http:\/\/|\/$/g, '')}</p>
      </section>
    </main>
  );
}

interface TrayProps {
  face: number | null;
  throws: number;
  still: boolean;
  flat: boolean;
  onSettled: (throws: number) => void;
  onFailure: () => void;
}

function Tray({ face, throws, still, flat, onSettled, onFailure }: TrayProps) {
  const { canvas, stage } = useDiceStage(onFailure);
  return (
    <div className="horse-tray">
      {face !== null &&
        (flat ? (
          <FlatDie face={face} />
        ) : (
          <DiceLane
            key={throws}
            id={`${throws}`}
            faces={[face]}
            lucky={face === 6}
            still={still}
            stage={stage}
            onSettled={() => onSettled(throws)}
            onFailure={onFailure}
          />
        ))}
      <canvas ref={canvas} aria-hidden="true" />
    </div>
  );
}
