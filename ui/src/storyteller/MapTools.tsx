import { useEffect, useRef, useState, type PointerEvent, type ReactNode } from 'react';
import type { Send } from '../ambiance/useRemote';
import { areaStyle } from '../people/mapPlaces';
import { MarksLayer } from '../people/MarksLayer';
import { isInside } from '../people/measures';
import type { MapMarks, MapMeasure } from '../people/types';
import type { OpenMap } from '../table/types';
import { t } from '../i18n';

/** What a finger does on the map. */
export type Tool = 'move' | 'paint' | 'measure' | 'point' | 'frame';

export interface ToolOptions {
  tool: Tool;
  /** Whether painting reveals. Otherwise it hides. */
  reveal: boolean;
  /** Of the brush, in cells. 0 surrounds a shape and fills it. */
  thickness: number;
  kind: MapMeasure['kind'];
  /** Whether the players see the measures. */
  shared: boolean;
}

export const firstOptions: ToolOptions = { tool: 'move', reveal: true, thickness: 2, kind: 'ruler', shared: true };

const tools: { id: Tool; label: string }[] = [
  { id: 'move', label: t`Déplacer` },
  { id: 'paint', label: t`Dévoiler` },
  { id: 'measure', label: t`Mesurer` },
  { id: 'point', label: t`Montrer` },
  { id: 'frame', label: t`Cadrer` },
];

const brushes: { thickness: number; label: string }[] = [
  { thickness: 1, label: t`Fin` },
  { thickness: 2, label: t`Moyen` },
  { thickness: 4, label: t`Large` },
  { thickness: 0, label: t`Contour` },
];

const kinds: { id: MapMeasure['kind']; label: string }[] = [
  { id: 'ruler', label: t`Règle` },
  { id: 'circle', label: t`Cercle` },
  { id: 'cone', label: t`Cône` },
  { id: 'line', label: t`Ligne` },
];

export const hints: Record<Exclude<Tool, 'move'>, string> = {
  paint: t`Passe le doigt sur la carte. Avec « Contour », entoure la zone.`,
  measure: t`Fais glisser le doigt d'un point à l'autre.`,
  point: t`Garde le doigt sur la carte : les joueurs voient où il est.`,
  frame: t`Entoure la partie à montrer en grand sur l'écran partagé.`,
};

interface BarProps {
  map: OpenMap;
  options: ToolOptions;
  onChange: (options: ToolOptions) => void;
  send: Send;
}

export function ToolBar({ map, options, onChange, send }: BarProps) {
  const { tool, reveal, thickness, kind, shared } = options;
  const [sure, setSure] = useState(false);
  useEffect(() => setSure(false), [tool]);
  const change = (changes: Partial<ToolOptions>) => onChange({ ...options, ...changes });

  return (
    <div className="map-tools">
      <Choice label={t`Outil`}>
        {tools.map(({ id, label }) => (
          <button key={id} type="button" className="vg-button" aria-pressed={tool === id} onClick={() => change({ tool: id })}>
            {label}
          </button>
        ))}
      </Choice>
      {tool === 'paint' && (
        <>
          <Choice label={t`Effet`}>
            <button type="button" className="vg-button" aria-pressed={reveal} onClick={() => change({ reveal: true })}>
              {t`Révéler`}
            </button>
            <button type="button" className="vg-button" aria-pressed={!reveal} onClick={() => change({ reveal: false })}>
              {t`Cacher`}
            </button>
          </Choice>
          <Choice label={t`Pinceau`}>
            {brushes.map((brush) => (
              <button key={brush.thickness} type="button" className="vg-button" aria-pressed={thickness === brush.thickness} onClick={() => change({ thickness: brush.thickness })}>
                {brush.label}
              </button>
            ))}
          </Choice>
          <div className="actions">
            <button type="button" className="vg-button" disabled={!map.canUndo} onClick={() => void send('UndoPaint', map.id)}>
              {t`Annuler le dernier trait`}
            </button>
            <button type="button" className="vg-button" onClick={() => void send('PaintWholeMap', map.id, false)}>
              {t`Tout cacher`}
            </button>
            <button
              type="button"
              className="vg-button"
              onClick={() => {
                // The players would have seen it all before it is undone.
                if (sure) void send('PaintWholeMap', map.id, true);
                setSure(!sure);
              }}
            >
              {sure ? t`Oui, tout révéler` : t`Tout révéler`}
            </button>
          </div>
        </>
      )}
      {tool === 'measure' && (
        <>
          <Choice label={t`Forme`}>
            {kinds.map(({ id, label }) => (
              <button key={id} type="button" className="vg-button" aria-pressed={kind === id} onClick={() => change({ kind: id })}>
                {label}
              </button>
            ))}
          </Choice>
          <button type="button" className="vg-button" aria-pressed={shared} onClick={() => change({ shared: !shared })}>
            {t`Visible des joueurs`}
          </button>
        </>
      )}
      {tool === 'frame' && (
        <button type="button" className="vg-button" disabled={!map.players.view} onClick={() => void send('FrameMap', map.id, null)}>
          {t`Montrer toute la carte`}
        </button>
      )}
    </div>
  );
}

const Choice = ({ label, children }: { label: string; children: ReactNode }) => (
  <div className="vg-segments" role="group" aria-label={label}>
    {children}
  </div>
);

interface Point {
  x: number;
  y: number;
}

/** The screens of the room get no more than that many marks a second. */
const MARK_MS = 70;
/** How long the finger of the game master stays on the common screen once it is gone. */
const POINTER_STAYS = 1200;
const MAX_POINTS = 1000;

/** Over the map, while a tool other than moving is chosen. */
export function ToolLayer({ map, options, send }: { map: OpenMap; options: ToolOptions; send: Send }) {
  const { tool, reveal, thickness, kind, shared } = options;
  const [stroke, setStroke] = useState<Point[] | null>(null);
  const [drag, setDrag] = useState<{ from: Point; to: Point } | null>(null);
  const [finger, setFinger] = useState<Point | null>(null);
  const held = useRef(false);
  const mark = useMarks(map.id, send);

  const measure = tool === 'measure' && drag ? { kind, ...drag } : null;
  const inside = measure ? map.tokens.filter((token) => isInside(measure, { x: token.x + 0.5 / map.columns, y: token.y + 0.5 / map.rows }, map.players)) : [];

  // Another tool, or another shape, starts with a clean map.
  useEffect(() => {
    setStroke(null);
    setDrag(null);
    setFinger(null);
  }, [tool, kind]);
  useEffect(() => {
    mark({ measure: shared ? measure : null, pointer: finger }, !held.current);
    // The measure is made anew at each drawing: what it is made of tells when it changes.
  }, [drag, kind, tool, shared, finger]); // eslint-disable-line

  const pointUnder = (event: PointerEvent<HTMLElement>): Point => {
    const box = event.currentTarget.getBoundingClientRect();
    const within = (value: number) => Math.round(Math.min(1, Math.max(0, value)) * 10000) / 10000;
    return { x: within((event.clientX - box.left) / box.width), y: within((event.clientY - box.top) / box.height) };
  };
  /** In the middle of a cell, or on its corner. */
  const snapped = ({ x, y }: Point): Point => ({
    x: Math.round(x * map.columns * 2) / 2 / map.columns,
    y: Math.round(y * map.rows * 2) / 2 / map.rows,
  });

  const press = (event: PointerEvent<HTMLElement>) => {
    if (event.button !== 0 || held.current) return;
    event.currentTarget.setPointerCapture(event.pointerId);
    held.current = true;
    const point = pointUnder(event);
    if (tool === 'paint') setStroke([point]);
    else if (tool === 'point') setFinger(point);
    else if (tool === 'measure') setDrag({ from: snapped(point), to: snapped(point) });
    else setDrag({ from: point, to: point });
  };

  const move = (event: PointerEvent<HTMLElement>) => {
    if (!held.current) return;
    const point = pointUnder(event);
    if (tool === 'paint') {
      const last = stroke?.at(-1);
      const far = !last || Math.hypot((point.x - last.x) * map.columns, (point.y - last.y) * map.rows) > 0.12;
      if (far && stroke && stroke.length < MAX_POINTS) setStroke([...stroke, point]);
    } else if (tool === 'point') setFinger(point);
    else if (drag) setDrag({ ...drag, to: tool === 'measure' ? snapped(point) : point });
  };

  const release = () => {
    if (!held.current) return;
    held.current = false;
    if (tool === 'paint' && stroke) {
      const drawn = thickness > 0 || stroke.length > 2;
      const done = drawn ? send('PaintMap', map.id, stroke.flatMap(({ x, y }) => [x, y]), thickness, reveal) : Promise.resolve(false);
      // The stroke stays until the map has changed under it.
      void done.then(() => setStroke((now) => (now === stroke ? null : now)));
    } else if (tool === 'point') setFinger(null);
    else if (tool === 'frame' && drag) {
      const area = areaOf(drag);
      if (area.width * map.columns > 0.5 && area.height * map.rows > 0.5) void send('FrameMap', map.id, area);
      setDrag(null);
    }
  };

  const cells = stroke?.map(({ x, y }) => `${x * map.columns} ${y * map.rows}`).join('L');
  return (
    <div className="tool-layer" role="application" aria-label={t`Carte, outil en main`} onPointerDown={press} onPointerMove={move} onPointerUp={release} onPointerCancel={release}>
      {cells && (
        <svg className={reveal ? 'stroke is-revealing' : 'stroke'} viewBox={`0 0 ${map.columns} ${map.rows}`} preserveAspectRatio="none" aria-hidden="true">
          {thickness > 0 ? <path d={`M${cells}l0.001 0`} strokeWidth={thickness} /> : <path className="is-outline" d={`M${cells}z`} vectorEffect="non-scaling-stroke" />}
        </svg>
      )}
      {tool === 'frame' && drag && <div className="map-view is-drawn" style={areaStyle(areaOf(drag))} />}
      <MarksLayer marks={{ measure, pointer: finger }} map={map.players} />
      {inside.length > 0 && <p className="measure-inside">{t`Dans la zone : ${inside.map((token) => token.name).join(', ')}`}</p>}
    </div>
  );
}

const areaOf = ({ from, to }: { from: Point; to: Point }) => ({
  x: Math.min(from.x, to.x),
  y: Math.min(from.y, to.y),
  width: Math.abs(from.x - to.x),
  height: Math.abs(from.y - to.y),
});

/** Sends the marks to the common screen, not too often, and the last one always. */
function useMarks(mapId: string, send: Send) {
  const state = useRef<{ timer?: number; last: number; shown: boolean }>({ last: 0, shown: false });
  useEffect(
    () => () => {
      window.clearTimeout(state.current.timer);
      if (state.current.shown) void send('MarkMap', mapId, { measure: null, pointer: null });
      state.current.shown = false;
    },
    [mapId, send],
  );
  return (marks: MapMarks, gone: boolean) => {
    const { current } = state;
    const empty = !marks.measure && !marks.pointer;
    if (empty && !current.shown) return;
    window.clearTimeout(current.timer);
    const wait = empty && gone ? POINTER_STAYS : Math.max(0, current.last + MARK_MS - performance.now());
    current.timer = window.setTimeout(() => {
      current.last = performance.now();
      current.shown = !empty;
      void send('MarkMap', mapId, marks);
    }, wait);
  };
}
