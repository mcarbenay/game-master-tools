import { useEffect, useRef, useState } from 'react';
import type { Person } from '../people/types';
import type { ExtraState, ExtraView } from './types';
import { language, t } from '../i18n';

/** After which a page that says nothing is taken for lost. A game server takes a while to start. */
const PATIENCE_MS = 20_000;

interface Props {
  extra: ExtraState;
  view: ExtraView | null;
  /** null on the common screen. */
  me: Person | null;
  onPlay?: (move: unknown) => Promise<boolean>;
}

/** The page of a game, kept apart: it only knows what it is told here, and can only send moves. */
export function ExtraPage({ extra, view, me, onPlay }: Props) {
  const frame = useRef<HTMLIFrameElement>(null);
  const [ready, setReady] = useState(false);
  const [height, setHeight] = useState(0);
  const [late, setLate] = useState(false);
  const [attempt, setAttempt] = useState(0);
  const play = useRef(onPlay);
  play.current = onPlay;

  useEffect(() => {
    const tell = (message: object) => frame.current?.contentWindow?.postMessage({ viginti: 1, ...message }, '*');
    const listen = ({ source, data }: MessageEvent) => {
      if (!frame.current || source !== frame.current.contentWindow || data?.viginti !== 1) return;
      if (data.type === 'ready') setReady(true);
      if (data.type === 'height' && Number.isFinite(data.height)) setHeight(data.height);
      if (data.type === 'play') void (play.current?.(data.move) ?? Promise.resolve(false)).then((accepted) => tell({ type: 'played', accepted }));
    };
    window.addEventListener('message', listen);
    return () => window.removeEventListener('message', listen);
  }, []);

  // Both halves of the same step, or the page would show a mix of two moments.
  const whole = view !== null && view.id === extra.id && view.step === extra.step;
  useEffect(() => {
    if (!ready || !whole) return;
    const { players, step, table, finished } = extra;
    const state = { language, me: me && { id: me.id, name: me.name, gameMaster: me.gameMaster }, players, step, table, mine: view.view, finished };
    frame.current?.contentWindow?.postMessage({ viginti: 1, type: 'state', state }, '*');
    // The rest only changes along with the step.
  }, [ready, whole, extra.step, me?.id, me?.gameMaster]);

  useEffect(() => {
    if (ready) return;
    const timer = window.setTimeout(() => setLate(true), PATIENCE_MS);
    return () => window.clearTimeout(timer);
  }, [ready, attempt]);

  return (
    <div className="extra-page">
      {!ready && !late && <p className="vg-quiet">{t`Le jeu démarre…`}</p>}
      {!ready && late && (
        <div className="vg-notice" role="alert">
          <p>{t`Le jeu ne répond pas.`}</p>
          <button
            type="button"
            className="vg-button"
            onClick={() => {
              setLate(false);
              setAttempt(attempt + 1);
            }}
          >
            {t`Réessayer`}
          </button>
        </div>
      )}
      <iframe
        key={attempt}
        ref={frame}
        src={extra.page}
        title={extra.title}
        sandbox="allow-scripts allow-forms"
        style={me ? { height } : undefined}
        hidden={!ready}
      />
    </div>
  );
}
