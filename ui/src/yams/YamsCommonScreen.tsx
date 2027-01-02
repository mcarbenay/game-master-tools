import { useEffect, useRef, useState } from 'react';
import { dottedKit } from '../dice/kits';
import type { DiceStage } from '../dice/stage';
import { useDiceStage } from '../dice/useDiceStage';
import { FlatDie } from './FlatDie';
import { lineOf, verdictOf, type YamsState } from './types';
import { YamsSheet } from './YamsSheet';
import { t } from '../i18n';

interface Props {
  yams: YamsState;
  joinAddress: string;
  onClick: () => void;
}

/** The scores on one side, and the dice that roll on the other. */
export function YamsCommonScreen({ yams, joinAddress, onClick }: Props) {
  const { players, turnId, throws, maxThrows, last, winnerIds } = yams;
  // A television that slept may lose what it drew: the dice start over, then stay flat.
  const [failures, setFailures] = useState(0);
  const finished = winnerIds.length > 0;
  const current = players.find((player) => player.id === turnId)!;
  const scorer = last && players.find((player) => player.id === last.playerId);

  return (
    <main className="yams-common vg vg-screen" onClick={onClick}>
      <YamsSheet yams={yams} />
      <section>
        <h1 className="vg-name">{finished ? verdictOf(yams) : t`À ${current.name} de jouer`}</h1>
        {!finished && (
          <p role="status">
            {throws > 0
              ? t`Lancer ${throws} sur ${maxThrows}`
              : last && scorer
                ? t`${scorer.name} : ${lineOf(last.box).name}, ${last.points}`
                : t`Bonne chance à tous !`}
          </p>
        )}
        {finished ? (
          <ol className="yams-ranking">
            {[...players]
              .sort((a, b) => b.total - a.total)
              .map(({ id, name, total }) => (
                <li key={id} data-winner={winnerIds.includes(id)}>
                  <span>{name}</span>
                  <strong>{total}</strong>
                </li>
              ))}
          </ol>
        ) : (
          <Tray key={failures} yams={yams} flat={failures >= 3} onFailure={() => setFailures((count) => count + 1)} />
        )}
        <p className="vg-quiet">{joinAddress.replace(/^http:\/\/|\/$/g, '')}</p>
      </section>
    </main>
  );
}

/** The dice just thrown, and under them those that the player keeps. */
function Tray({ yams: { step, throws, dice, held }, flat, onFailure }: { yams: YamsState; flat: boolean; onFailure: () => void }) {
  const { canvas, stage } = useDiceStage(onFailure);
  /** The last throw that everyone has seen. What a page finds when it opens lies still. */
  const [seen, setSeen] = useState(step);
  const thrown = useRef({ step, held });
  if (thrown.current.step !== step) thrown.current = { step, held };
  const rolling = !flat && throws > 0 && seen !== step;
  // The player may already choose: the dice first finish rolling here.
  const kept = rolling ? thrown.current.held : held;
  const ranks = dice.map((_, rank) => rank);
  const lucky = dice.length > 0 && dice.every((face) => face === dice[0]);
  const lanes = [
    { name: 'rolled', ranks: ranks.filter((rank) => !kept.includes(rank)) },
    { name: 'kept', ranks: ranks.filter((rank) => kept.includes(rank)) },
  ];

  return (
    <div className="yams-tray">
      {lanes.map(({ name, ranks }) => (
        <div key={name} className={`yams-lane is-${name}`}>
          {name === 'kept' && ranks.length > 0 && <span>{t`Gardés`}</span>}
          {ranks.length > 0 &&
            (flat ? (
              <div className="yams-flat">
                {ranks.map((rank) => (
                  <FlatDie key={rank} face={dice[rank]} />
                ))}
              </div>
            ) : (
              <Lane
                key={`${step} ${ranks.join()}`}
                id={`${step} ${name} ${ranks.join()}`}
                faces={ranks.map((rank) => dice[rank])}
                lucky={lucky}
                still={!rolling || name === 'kept'}
                stage={stage}
                onSettled={() => name === 'rolled' && setSeen(step)}
                onFailure={onFailure}
              />
            ))}
        </div>
      ))}
      <canvas ref={canvas} aria-hidden="true" />
    </div>
  );
}

interface LaneProps {
  id: string;
  faces: number[];
  /** All five alike: they shine. */
  lucky: boolean;
  still: boolean;
  stage: DiceStage | null;
  onSettled: () => void;
  onFailure: () => void;
}

function Lane({ stage, ...props }: LaneProps) {
  const place = useRef<HTMLDivElement>(null);
  // Later news of the match do not throw the dice again.
  const first = useRef(props);

  useEffect(() => {
    const { id, faces, lucky, still, onSettled, onFailure } = first.current;
    if (!stage || !place.current) return;
    const tone = lucky ? 'good' : 'neutral';
    try {
      stage.throwDice(
        id,
        place.current,
        faces.map((face) => ({ sides: 6, face, tone, wave: 0 })),
        dottedKit,
        still || matchMedia('(prefers-reduced-motion: reduce)').matches,
        onSettled,
      );
    } catch {
      onFailure();
    }
    return () => stage.remove(id);
  }, [stage]);

  return <div ref={place} className="yams-place" role="img" aria-label={t`Dés : ${props.faces.join(', ')}`} />;
}
