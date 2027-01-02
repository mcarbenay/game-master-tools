import { HubConnectionBuilder, HubConnectionState, LogLevel } from '@microsoft/signalr';
import { useCallback, useEffect, useMemo, useState } from 'react';
import type { CharactersState } from '../characters/types';
import type { ExtrasState } from '../extras/types';
import type { LocksState } from '../locks/types';
import type { Person } from '../people/types';
import type { MapsState, TableStatus, ToolsState } from '../table/types';
import { received } from '../table/useTimeLeft';
import type { AppState, LightsState, Scene, Sound } from './types';
import { t } from '../i18n';

const RETRY_MS = 2000;
const ERROR_MS = 6000;

const reasonOf = (exception: unknown) =>
  (exception instanceof Error ? exception.message : '').split('HubException: ')[1] ?? t`La commande n'a pas abouti.`;

/** Live link with the server: it owns the state, the screen only displays it. */
export function useRemote() {
  const [state, setState] = useState<AppState | null>(null);
  const [sounds, setSounds] = useState<Sound[]>([]);
  const [scenes, setScenes] = useState<Scene[]>([]);
  const [table, setTable] = useState<TableStatus | null>(null);
  const [maps, setMaps] = useState<MapsState>({ maps: [], open: null, items: [], states: [] });
  const [characters, setCharacters] = useState<CharactersState>({
    system: null,
    sheets: [],
    journal: [],
    teamId: null,
    playedScenes: [],
    journalVersion: 0,
    teamGauges: {},
    teamMedias: [],
    voices: { cooldown: 0, muted: false, mutedPlayers: [] },
  });
  const [tools, setTools] = useState<ToolsState>({ timer: null, counters: null });
  const [lights, setLights] = useState<LightsState>({ lamps: [], light: null, on: true, brightness: 1 });
  const [extras, setExtras] = useState<ExtrasState>({ packages: [], address: null });
  const [locks, setLocks] = useState<LocksState>({ tableCode: false, privateCode: false, privateOpen: false });
  const [people, setPeople] = useState<Person[]>([]);
  const [connected, setConnected] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const connection = useMemo(
    () => new HubConnectionBuilder().withUrl('/ambiance/live').configureLogging(LogLevel.None).build(),
    [],
  );

  useEffect(() => {
    let closed = false;
    let timer: number | undefined;

    connection.on('State', setState);
    connection.on('Library', setSounds);
    connection.on('Scenes', setScenes);
    connection.on('Table', setTable);
    connection.on('Maps', setMaps);
    connection.on('Characters', setCharacters);
    connection.on('People', setPeople);
    connection.on('Lights', setLights);
    connection.on('Extras', setExtras);
    connection.on('Locks', setLocks);
    connection.on('Tools', (next: ToolsState) => setTools({ ...next, timer: received(next.timer) }));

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
    async <T>(command: string, ...args: unknown[]): Promise<T | null> => {
      try {
        return await connection.invoke<T>(command, ...args);
      } catch (exception) {
        setError(reasonOf(exception));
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
        setError(reasonOf(exception));
        return false;
      }
    },
    [connection],
  );

  return { state, sounds, scenes, table, maps, characters, people, tools, lights, extras, locks, connected, error, send, ask };
}

export type Remote = ReturnType<typeof useRemote>;
export type Send = ReturnType<typeof useRemote>['send'];
export type Ask = ReturnType<typeof useRemote>['ask'];
