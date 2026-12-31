import { HubConnectionBuilder, LogLevel } from '@microsoft/signalr';
import { useCallback, useEffect, useRef, useState } from 'react';
import { whoAmI } from './api';
import type { Person, RoomState } from './types';
import { speak } from '../i18n';

const RETRY_MS = 2000;

/** Live link of every screen, with or without an account. */
export function useRoom() {
  const [room, setRoom] = useState<RoomState | null>(null);
  /** undefined until the server has said who holds this device. */
  const [me, setMe] = useState<Person | null | undefined>(undefined);
  const [connected, setConnected] = useState(false);
  const [visit, setVisit] = useState(0);
  const version = useRef<string | null>(null);

  useEffect(() => {
    let closed = false;
    let timer: number | undefined;
    const connection = new HubConnectionBuilder().withUrl('/room/live').configureLogging(LogLevel.None).build();

    connection.on('Room', (next: RoomState) => {
      version.current ??= next.version;
      // This page belongs to the version that served it.
      if (next.version !== version.current) {
        location.reload();
        return;
      }
      if (!speak(next.language)) return;
      setRoom(next);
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

  return { room, me, connected, reconnect };
}
