import { useState } from 'react';
import type { AskRoom } from '../people/useRoom';

/** Commands about this step of the match, one at a time. */
export function useAct(ask: AskRoom, step: number) {
  const [busy, setBusy] = useState(false);
  const act = async (command: string, ...args: unknown[]) => {
    setBusy(true);
    await ask(command, step, ...args);
    setBusy(false);
  };
  return { busy, act };
}

export type Act = ReturnType<typeof useAct>['act'];
