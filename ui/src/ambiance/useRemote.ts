import { HubConnectionBuilder, HubConnectionState, LogLevel } from '@microsoft/signalr';
import { useCallback, useEffect, useMemo, useState } from 'react';
import type { Person } from '../people/types';
import type { TableStatus } from '../table/types';
import type { AppState, Scene, Sound } from './types';

const RETRY_MS = 2000;
const ERROR_MS = 6000;

/** Live link with the server: it owns the state, the screen only displays it. */
export function useRemote() {
  const [state, setState] = useState<AppState | null>(null);
  const [receivedAt, setReceivedAt] = useState(0);
  const [sounds, setSounds] = useState<Sound[]>([]);
  const [scenes, setScenes] = useState<Scene[]>([]);
  const [table, setTable] = useState<TableStatus | null>(null);
  const [people, setPeople] = useState<Person[]>([]);
  const [connected, setConnected] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const connection = useMemo(
    () => new HubConnectionBuilder().withUrl('/ambiance/direct').configureLogging(LogLevel.None).build(),
    [],
  );

  useEffect(() => {
    let closed = false;
    let timer: number | undefined;

    connection.on('State', (next: AppState) => {
      setState(next);
      setReceivedAt(performance.now());
    });
    connection.on('Library', setSounds);
    connection.on('Scenes', setScenes);
    connection.on('Table', setTable);
    connection.on('People', setPeople);

    // A phone that wakes up after an hour must reconnect by itself, so it never gives up.
    const connect = async () => {
      try {
        await connection.start();
        if (!closed) setConnected(true);
      } catch {
        if (!closed) timer = window.setTimeout(connect, RETRY_MS);
      }
    };
    connection.onclose(() => {
      setConnected(false);
      if (!closed) timer = window.setTimeout(connect, RETRY_MS);
    });
    void connect();

    return () => {
      closed = true;
      window.clearTimeout(timer);
      void connection.stop();
    };
  }, [connection]);

  useEffect(() => {
    if (!error) return;
    const timer = window.setTimeout(() => setError(null), ERROR_MS);
    return () => window.clearTimeout(timer);
  }, [error]);

  /** Like send, for the commands that answer something. */
  const ask = useCallback(
    async <T>(command: string): Promise<T | null> => {
      try {
        return await connection.invoke<T>(command);
      } catch {
        setError("La commande n'a pas abouti.");
        return null;
      }
    },
    [connection],
  );

  const send = useCallback(
    async (command: string, ...args: unknown[]): Promise<boolean> => {
      if (connection.state !== HubConnectionState.Connected) return false;
      try {
        await connection.invoke(command, ...args);
        return true;
      } catch (exception) {
        const text = exception instanceof Error ? exception.message : '';
        setError(text.split('HubException: ')[1] ?? "La commande n'a pas abouti.");
        return false;
      }
    },
    [connection],
  );

  return { state, receivedAt, sounds, scenes, table, people, connected, error, send, ask };
}

export type Remote = ReturnType<typeof useRemote>;
export type Send = ReturnType<typeof useRemote>['send'];
