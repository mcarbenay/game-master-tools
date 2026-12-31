import { useCallback, useEffect, useRef, useState } from 'react';

export type UpdateStep = 'idle' | 'checking' | 'downloading' | 'installing' | 'restarting';

export interface UpdateStatus {
  current: string;
  supported: boolean;
  available: string | null;
  step: UpdateStep;
  progress: number;
  problem: 'unreachable' | 'damaged' | 'failed' | null;
  checkedAt: string | null;
  rolledBack: string | null;
}

const IDLE_INTERVAL = 60_000;
const BUSY_INTERVAL = 1_000;

async function call(action: '' | '/chercher' | '/installer'): Promise<UpdateStatus> {
  const response = await fetch(`/mise-a-jour${action}`, { method: action ? 'POST' : 'GET' });
  if (!response.ok) throw new Error(response.statusText);
  return (await response.json()) as UpdateStatus;
}

export function useUpdates() {
  const [status, setStatus] = useState<UpdateStatus | null>(null);
  const firstVersion = useRef<string | null>(null);

  const receive = useCallback((next: UpdateStatus) => {
    firstVersion.current ??= next.current;
    // This page belongs to the version that served it.
    if (next.current !== firstVersion.current) location.reload();
    else setStatus(next);
  }, []);

  const run = useCallback(
    async (action: '' | '/chercher' | '/installer') => {
      try {
        receive(await call(action));
      } catch {
        // The server is restarting or out of reach: the next call will tell.
      }
    },
    [receive],
  );

  const busy = status !== null && status.step !== 'idle';
  useEffect(() => {
    void run('');
    const timer = setInterval(() => void run(''), busy ? BUSY_INTERVAL : IDLE_INTERVAL);
    return () => clearInterval(timer);
  }, [run, busy]);

  const check = useCallback(() => run('/chercher'), [run]);
  const install = useCallback(() => run('/installer'), [run]);
  return { status, check, install };
}

export type Updates = ReturnType<typeof useUpdates>;
