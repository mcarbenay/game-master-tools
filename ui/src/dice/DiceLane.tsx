import { useEffect, useRef } from 'react';
import { t } from '../i18n';
import { dottedKit } from './kits';
import type { DiceStage } from './stage';

interface LaneProps {
  id: string;
  faces: number[];
  /** They shine. */
  lucky: boolean;
  still: boolean;
  stage: DiceStage | null;
  onSettled: () => void;
  onFailure: () => void;
}

/** Dice with dots that roll in their own place of the stage. */
export function DiceLane({ stage, ...props }: LaneProps) {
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
