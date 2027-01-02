import { HubConnectionBuilder, HubConnectionState, LogLevel, type HubConnection } from '@microsoft/signalr';
import { useCallback, useEffect, useRef, useState } from 'react';
import { whoAmI } from './api';
import type { SheetState } from '../characters/types';
import type { ExtraView } from '../extras/types';
import type { OwnCards } from '../poker/types';
import type { OwnHand } from '../tricks/types';
import { received } from '../table/useTimeLeft';
import type { MapMarks, Person, RoomState } from './types';
import { speak, t } from '../i18n';

const RETRY_MS = 2000;
const PROBLEM_MS = 6000;

/** Sends a command of the player. Answers null when it failed, and the reason is then shown. */
export type AskRoom = <T>(command: string, ...args: unknown[]) => Promise<T | null>;

/** Live link of every screen, with or without an account. */
export function useRoom() {
  const [room, setRoom] = useState<RoomState | null>(null);
  /** undefined until the server has said who holds this device. */
  const [me, setMe] = useState<Person | null | undefined>(undefined);
  const [sheet, setSheet] = useState<SheetState>({ system: null, sheet: null, characters: [], team: null, journal: 0, teamMedias: [], voices: { muted: false, wait: 0 }, mine: [], teamGauges: {} });
  const [cards, setCards] = useState<OwnCards | null>(null);
  const [hand, setHand] = useState<OwnHand | null>(null);
  const [marks, setMarks] = useState<MapMarks>({ measure: null, pointer: null });
  const [view, setView] = useState<ExtraView | null>(null);
  const [problem, setProblem] = useState('');
  const [connected, setConnected] = useState(false);
  const link = useRef<HubConnection | null>(null);
  const [visit, setVisit] = useState(0);
  const version = useRef<string | null>(null);

  useEffect(() => {
    let closed = false;
    let timer: number | undefined;
    const connection = new HubConnectionBuilder().withUrl('/room/live').configureLogging(LogLevel.None).build();
    link.current = connection;
    connection.on('Sheet', setSheet);
    connection.on('Marks', setMarks);
    connection.on('Cards', setCards);
    connection.on('Hand', setHand);
    connection.on('Extra', setView);

    connection.on('Room', (next: RoomState) => {
      version.current ??= next.version;
      // This page belongs to the version that served it.
      if (next.version !== version.current) {
        location.reload();
        return;
      }
      if (!speak(next.language)) return;
      setRoom({ ...next, timer: received(next.timer) });
      // The role may have been handed over.
      whoAmI().then(
        (person) => !closed && setMe(person),
        () => {},
      );
    });

    const connect = async () => {
      try {
        await connection.start();
        if (!closed) setConnected(true);
      } catch {
        if (!closed) timer = window.setTimeout(connect, RETRY_MS);
      }
    };
    connection.onclose(() => {
      if (closed) return;
      setConnected(false);
      timer = window.setTimeout(connect, RETRY_MS);
    });
    void connect();

    return () => {
      closed = true;
      window.clearTimeout(timer);
      void connection.stop();
    };
  }, [visit]);

  /** To call once the device has changed hands: the server only reads the cookie when a link opens. */
  const reconnect = useCallback(() => setVisit((n) => n + 1), []);

  useEffect(() => {
    if (!problem) return;
    const timer = window.setTimeout(() => setProblem(''), PROBLEM_MS);
    return () => window.clearTimeout(timer);
  }, [problem]);

  const ask: AskRoom = useCallback(async <T,>(command: string, ...args: unknown[]) => {
    if (link.current?.state !== HubConnectionState.Connected) {
      setProblem(t`La table ne répond pas. Vérifie le Wi-Fi, puis réessaie.`);
      return null;
    }
    try {
      // A command that answers nothing gives null, which here means that it failed.
      return ((await link.current.invoke(command, ...args)) ?? undefined) as T;
    } catch (exception) {
      const text = exception instanceof Error ? exception.message : '';
      setProblem(text.split('HubException: ')[1] ?? t`La commande n'a pas abouti.`);
      return null;
    }
  }, []);

  return { room, me, sheet, cards, hand, view, marks, ask, problem, connected, reconnect };
}
