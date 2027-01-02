import { useEffect, useRef, useState } from 'react';
import type { DiceStage } from './stage';

/**
 * Where dice roll, once what it takes to draw them has arrived.
 * @param onFailure This screen cannot draw them, or no longer.
 */
export function useDiceStage(onFailure: () => void) {
  const canvas = useRef<HTMLCanvasElement>(null);
  const [stage, setStage] = useState<DiceStage | null>(null);
  const failed = useRef(onFailure);

  useEffect(() => {
    let left = false;
    let opened: DiceStage | undefined;
    // Heavy, and only for the screens that show dice.
    void import('./stage')
      .then(({ DiceStage }) => DiceStage.open(canvas.current!, () => failed.current()))
      .then((open) => {
        if (left) return open.close();
        opened = open;
        setStage(open);
      })
      .catch(() => !left && failed.current());
    return () => {
      left = true;
      opened?.close();
    };
  }, []);

  return { canvas, stage };
}
