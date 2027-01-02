import { useEffect, useRef, useState } from 'react';
import type { AskRoom } from '../people/useRoom';
import { FlatDie } from '../dice/FlatDie';
import { lineOf, lowerLines, upperLines, type YamsBox, type YamsState } from './types';
import { t } from '../i18n';

/** The phone waits for the dice of the shared screen, so as not to tell before them. */
const ROLLING_MS = 2500;
const FACES = [1, 2, 3, 4, 5, 6];

interface Props {
  yams: YamsState;
  ask: AskRoom;
  /** Whether this device throws the dice. Otherwise it only watches. */
  playing: boolean;
}

/** The dice of the current turn, and what can be done with them. */
export function YamsTurn({ yams, ask, playing }: Props) {
  const { step, dice, held, throws, maxThrows, options } = yams;
  const [busy, setBusy] = useState(false);
  const [chosen, setChosen] = useState<{ step: number; box: YamsBox } | null>(null);
  /** Stays from one turn to the next: real dice are for the whole game. */
  const [typing, setTyping] = useState(false);
  const rolling = useRolling(yams);
  const last = throws === maxThrows;
  const box = chosen?.step === step ? chosen.box : null;

  const act = async (command: string, ...args: unknown[]) => {
    setBusy(true);
    await ask(command, step, ...args);
    setBusy(false);
  };

  if (throws === 0) {
    if (!playing) return null;
    if (typing) return <RealDice busy={busy} onType={(faces) => void act('TypeYams', faces)} onClose={() => setTyping(false)} />;
    return (
      <div className="yams-start">
        <button type="button" className="vg-button is-primary" disabled={busy} onClick={() => void act('ThrowYams')}>
          {t`Lancer les dés`}
        </button>
        <button type="button" className="vg-link" onClick={() => setTyping(true)}>
          {t`J'ai lancé de vrais dés`}
        </button>
      </div>
    );
  }

  const option = ({ box: id, name, rule }: (typeof upperLines)[number]) => {
    const points = options[id];
    if (points === undefined) return null;
    return (
      <button key={id} type="button" className="yams-option" data-empty={points === 0} aria-pressed={box === id} onClick={() => setChosen({ step, box: id })}>
        <span>
          {name}
          <br />
          <span className="vg-quiet">{rule}</span>
        </span>
        <strong>{points}</strong>
      </button>
    );
  };

  return (
    <>
      <div className="yams-dice">
        {dice.map((face, rank) => {
          const kept = held.includes(rank);
          const shown = rolling && !kept ? null : face;
          return (
            <button
              key={rank}
              type="button"
              aria-pressed={kept}
              aria-label={shown ? (kept ? t`Dé ${face}, gardé` : t`Dé ${face}`) : t`Le dé roule`}
              disabled={!playing || last || rolling}
              onClick={() => void ask('HoldYams', step, rank, !kept)}
            >
              <FlatDie face={shown} />
            </button>
          );
        })}
      </div>
      <p className="yams-hint vg-quiet" role="status">
        {rolling ? t`Les dés roulent…` : t`Lancer ${throws} sur ${maxThrows}.`} {playing && !rolling && (last ? t`Choisis une case.` : t`Touche les dés à garder.`)}
      </p>
      {playing && !rolling && (
        <>
          {!last && (
            <button type="button" className="vg-button is-again" disabled={busy || held.length === dice.length} onClick={() => void act('ThrowYams')}>
              {held.length === 0 ? t`Tout relancer` : t`Relancer les autres dés`}
            </button>
          )}
          <div className="yams-options">
            <div>{upperLines.map(option)}</div>
            <div>{lowerLines.map(option)}</div>
          </div>
          {box && (
            <div className="yams-confirm">
              <button type="button" className="vg-button is-primary" disabled={busy} onClick={() => void act('ScoreYams', box)}>
                {options[box] ? t`Marquer ${options[box]} : ${lineOf(box).name}` : t`Barrer : ${lineOf(box).name}`}
              </button>
            </div>
          )}
        </>
      )}
    </>
  );
}

/** Whether the last throw is too recent to be told. A page that opens does not wait. */
function useRolling({ step, throws }: YamsState) {
  const [told, setTold] = useState(step);
  const first = useRef(true);
  useEffect(() => {
    if (first.current) {
      first.current = false;
      return;
    }
    const timer = window.setTimeout(() => setTold(step), throws === 0 ? 0 : ROLLING_MS);
    return () => window.clearTimeout(timer);
  }, [step, throws]);
  return throws > 0 && told !== step;
}

/** What the real dice show once the player has finished throwing them. */
function RealDice({ busy, onType, onClose }: { busy: boolean; onType: (faces: number[]) => void; onClose: () => void }) {
  const [faces, setFaces] = useState<number[]>([]);
  const full = faces.length === 5;
  return (
    <div className="yams-real">
      <p>{t`Fais tes lancers sur la table, puis touche les cinq faces obtenues.`}</p>
      <div className="yams-dice">
        {[0, 1, 2, 3, 4].map((rank) => (
          <button
            key={rank}
            type="button"
            aria-label={faces[rank] ? t`Retirer le dé ${faces[rank]}` : t`Dé à saisir`}
            disabled={!faces[rank]}
            onClick={() => setFaces(faces.filter((_, index) => index !== rank))}
          >
            {faces[rank] ? <FlatDie face={faces[rank]} /> : <span className="yams-slot" />}
          </button>
        ))}
      </div>
      <div className="yams-faces" role="group" aria-label={t`Faces`}>
        {FACES.map((face) => (
          <button key={face} type="button" className="vg-button" disabled={full} aria-label={t`Ajouter un ${face}`} onClick={() => setFaces([...faces, face])}>
            {face}
          </button>
        ))}
      </div>
      <button type="button" className="vg-button is-primary" disabled={!full || busy} onClick={() => onType(faces)}>
        {t`Utiliser ces dés`}
      </button>
      <button type="button" className="vg-link" onClick={onClose}>
        {t`Revenir aux dés de l'application`}
      </button>
    </div>
  );
}
