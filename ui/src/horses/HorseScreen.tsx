import { useEffect, useState } from 'react';
import { FlatDie } from '../dice/FlatDie';
import { GameFrame, type GameFrameProps } from '../games/GameFrame';
import type { AskRoom } from '../people/useRoom';
import { useAct } from '../tricks/useAct';
import { HorseBoard } from './HorseBoard';
import { lastLine, moveName, nameIn, type HorseState } from './types';
import { useRide } from './useRide';
import { t } from '../i18n';

/** About what the die takes on the shared screen. */
const ROLL_MS = 1400;

interface Props extends GameFrameProps {
  horses: HorseState;
  ask: AskRoom;
}

export function HorseScreen({ horses, ask, ...frame }: Props) {
  const { me } = frame;
  const { seats, turnId, moves, throws, last, winnerId, step } = horses;
  const { busy, act } = useAct(ask, step);
  /** The last throw seen to its end. */
  const [seen, setSeen] = useState(throws);
  const rolling = throws > seen;
  useEffect(() => {
    const timer = window.setTimeout(() => setSeen(throws), ROLL_MS);
    return () => window.clearTimeout(timer);
  }, [throws]);
  const ride = useRide(horses, rolling);
  /** Those without a phone, for whom the game master plays. */
  const [helped, setHelped] = useState<string[]>([]);
  /** Stays from one turn to the next: a real die is for the whole game. */
  const [typing, setTyping] = useState(false);

  const still = !rolling && !ride.riding;
  const mine = turnId === me.id;
  const helping = me.gameMaster && helped.includes(turnId);
  const playing = still && winnerId === null && (mine || helping);
  const choosing = playing && moves.length > 0;

  const title = () => {
    if (!still) return rolling ? t`Le dé roule` : t`${nameIn(horses, last!.playerId)} a fait ${last!.face}`;
    if (winnerId) return t`${nameIn(horses, winnerId)} gagne la partie !`;
    return mine ? (moves.length > 0 ? t`Choisis un cheval` : t`À toi de jouer`) : t`À ${nameIn(horses, turnId)} de jouer`;
  };

  return (
    <GameFrame
      {...frame}
      title={t`Petits chevaux`}
      finished={winnerId !== null}
      aside={
        <HorseBoard
          seats={ride.seats}
          turnId={still ? turnId : last!.playerId}
          moves={choosing ? moves : []}
          onMove={(horse) => !busy && void act('MoveHorse', horse)}
        />
      }
    >
      <h1 role="status">{title()}</h1>
      <div className="horse-last">
        {last && <FlatDie face={rolling ? null : last.face} />}
        <p>{still && lastLine(horses)}</p>
      </div>
      {choosing && (
        <div className="game-choices">
          {moves.map((move) => (
            <button key={move.horse} type="button" className="vg-button" disabled={busy} onClick={() => void act('MoveHorse', move.horse)}>
              {moveName(horses, move)}
            </button>
          ))}
        </div>
      )}
      {playing && !choosing && !typing && (
        <button type="button" className="vg-button is-primary" disabled={busy} onClick={() => void act('ThrowHorses', null)}>
          {t`Lancer le dé`}
        </button>
      )}
      {playing && !choosing && typing && (
        <>
          <p>{t`Lance ton dé sur la table, puis touche son résultat.`}</p>
          <div className="yams-faces" role="group" aria-label={t`Faces`}>
            {[1, 2, 3, 4, 5, 6].map((face) => (
              <button key={face} type="button" className="vg-button" disabled={busy} onClick={() => void act('ThrowHorses', face)}>
                {face}
              </button>
            ))}
          </div>
        </>
      )}
      {playing && !choosing && (
        <button type="button" className="vg-link" onClick={() => setTyping(!typing)}>
          {typing ? t`Revenir aux dés de l'application` : t`J'ai un vrai dé`}
        </button>
      )}
      {winnerId === null && me.gameMaster && !mine && (
        <label className="vg-check">
          <input
            type="checkbox"
            checked={helping}
            onChange={() => setHelped(helping ? helped.filter((id) => id !== turnId) : [...helped, turnId])}
          />
          {t`Jouer pour ${nameIn(horses, turnId)} sur cet appareil`}
        </label>
      )}
      {winnerId !== null && still && (me.gameMaster || seats.some((seat) => seat.id === me.id)) && (
        <button type="button" className="vg-button is-primary" disabled={busy} onClick={() => void act('PlayHorsesAgain')}>
          {t`Rejouer`}
        </button>
      )}
    </GameFrame>
  );
}
