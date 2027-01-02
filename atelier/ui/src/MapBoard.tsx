import { useEffect, useState, type CSSProperties, type PointerEvent } from 'react';
import { fileAddress, thumbnailAddress, type GameMap, type MapItem, type MapPoint, type MapRoom, type MapToken, type PlacedItem } from './api';
import { ItemDrawing } from './ItemDrawing';
import { areaBetween, cellAt, cornerAround, itemAt, shortName, turned, type Cell } from './mapGrid';
import { t } from './i18n';

/** One of the fixed tools, or the id of the token to place. */
export type MapTool = 'montrer' | 'piece' | 'depart' | 'objets' | (string & {});

interface Props {
  map: GameMap;
  /** Null when there is no picture to show. */
  imageId: string | null;
  tool: MapTool;
  onPress: (point: MapPoint) => void;
  onRoom: (from: Cell, to: Cell) => void;
  /** Those of the campaign. */
  items: MapItem[];
  /** The item about to be laid. */
  brush: { item: MapItem; turns: number } | null;
  /** One of those on the map. */
  selectedId: string | null;
  onSelect: (id: string | null) => void;
  onMove: (id: string, corner: MapPoint) => void;
  /** The picture of a token, or null. */
  pawnOf: (token: MapToken) => string | null;
}

const percent = (value: number) => `${value * 100}%`;
const place = (area: Pick<MapRoom, 'x' | 'y' | 'width' | 'height'>): CSSProperties => ({
  left: percent(area.x),
  top: percent(area.y),
  width: percent(area.width),
  height: percent(area.height),
});

export function MapBoard({ map, imageId, tool, onPress, onRoom, items, brush, selectedId, onSelect, onMove, pawnOf }: Props) {
  const { columns, rows, rooms, tokens, start } = map;
  const [corner, setCorner] = useState<Cell | null>(null);
  const [pointed, setPointed] = useState<Cell | null>(null);
  const [beganNow, setBeganNow] = useState(false);
  const [dragged, setDragged] = useState<{ id: string; grip: Cell; at: Cell } | null>(null);
  useEffect(() => {
    setCorner(null);
    setPointed(null);
  }, [tool]);

  const pointUnder = (event: PointerEvent<HTMLElement>): MapPoint => {
    const box = event.currentTarget.getBoundingClientRect();
    return { x: (event.clientX - box.left) / box.width, y: (event.clientY - box.top) / box.height };
  };

  const press = (event: PointerEvent<HTMLElement>) => {
    if (event.button !== 0) return;
    const point = pointUnder(event);
    if (tool === 'objets') {
      const found = itemAt(map.items, items, point, map);
      onSelect(found?.id ?? null);
      if (!found) return;
      event.currentTarget.setPointerCapture(event.pointerId);
      const at = cellAt(point, map);
      const first = cellAt({ x: found.x + 0.5 / columns, y: found.y + 0.5 / rows }, map);
      return setDragged({ id: found.id, grip: { column: at.column - first.column, row: at.row - first.row }, at });
    }
    if (tool !== 'piece') return onPress(point);
    event.currentTarget.setPointerCapture(event.pointerId);
    const cell = cellAt(point, map);
    setPointed(cell);
    setBeganNow(!corner);
    if (!corner) setCorner(cell);
  };

  // Releasing on the cell of the first corner leaves the room open: the other corner comes with a second click.
  const release = (event: PointerEvent<HTMLElement>) => {
    if (dragged) {
      const { x, y } = placeOf(map.items.find((one) => one.id === dragged.id)!);
      onMove(dragged.id, { x, y });
      return setDragged(null);
    }
    if (tool !== 'piece' || !corner) return;
    const cell = cellAt(pointUnder(event), map);
    if (beganNow && cell.column === corner.column && cell.row === corner.row) return;
    onRoom(corner, cell);
    setCorner(null);
  };

  const move = (event: PointerEvent<HTMLElement>) => {
    const cell = cellAt(pointUnder(event), map);
    if (dragged) setDragged({ ...dragged, at: cell });
    else if (brush || corner) setPointed(cell);
  };

  /** Where an item is, or where it is being dragged. */
  const placeOf = (placed: PlacedItem) => {
    if (dragged?.id !== placed.id) return placed;
    const shape = turned(items.find((item) => item.id === placed.itemId)!.shape, placed.turns);
    const within = (index: number, length: number, count: number) => Math.min(Math.max(0, count - length), Math.max(0, index));
    return {
      ...placed,
      x: within(dragged.at.column - dragged.grip.column, shape[0].length, columns) / columns,
      y: within(dragged.at.row - dragged.grip.row, shape.length, rows) / rows,
    };
  };

  const drawItem = (item: MapItem, { x, y }: MapPoint, turns: number, key: string, className: string) => {
    const shape = turned(item.shape, turns);
    return (
      <div key={key} className={className} style={place({ x, y, width: shape[0].length / columns, height: shape.length / rows })}>
        <ItemDrawing shape={shape} turns={turns} image={item.imageId && fileAddress(item.imageId)} name={item.name} blocking={item.blocking} />
      </div>
    );
  };

  const cellSize = { width: 1 / columns, height: 1 / rows };
  const description = rooms.map((room) => `${room.name} ${room.visible ? t`visible` : t`cachée`}`).join(', ');

  return (
    <div
      className={imageId ? 'board pictured' : 'board'}
      role="img"
      aria-label={description ? t`Carte ${map.name} : ${description}` : t`Carte ${map.name}`}
      style={{ '--columns': columns, '--rows': rows } as CSSProperties}
      onPointerDown={press}
      onPointerMove={move}
      onPointerUp={release}
      onPointerLeave={() => brush && setPointed(null)}
      onPointerCancel={() => {
        setCorner(null);
        setDragged(null);
      }}
    >
      {imageId && <img src={fileAddress(imageId)} alt="" draggable={false} />}
      <div className="grid-lines" />
      {rooms.map((room) => (
        <div key={room.id} className={room.visible ? 'room visible' : 'room'} style={place(room)}>
          <span>
            <strong>{room.name}</strong>
            <br />
            {room.visible ? t`Visible au départ` : t`Cachée`}
          </span>
        </div>
      ))}
      {map.items.map((placed) => {
        const item = items.find((one) => one.id === placed.itemId);
        if (!item) return null;
        const state = `${placed.id === selectedId ? ' chosen' : ''}${placed.hidden ? ' hidden-first' : ''}`;
        return drawItem(item, placeOf(placed), placed.turns, placed.id, `map-object${state}`);
      })}
      {brush && pointed && drawItem(brush.item, cornerAround(pointed, turned(brush.item.shape, brush.turns), map), brush.turns, 'brush', 'map-object ghost')}
      <div className={tool === 'depart' ? 'token players chosen' : 'token players'} style={place({ ...start, ...cellSize })}>
        <span>{t`PJ`}</span>
      </div>
      {tokens.map((token) => {
        const pawn = pawnOf(token);
        const state = `${tool === token.id ? ' chosen' : ''}${token.hidden ? ' hidden-first' : ''}`;
        return (
          <div key={token.id} className={`token${state}`} style={place({ ...token, ...cellSize })} title={token.name}>
            <span>{pawn ? <img src={thumbnailAddress(pawn)} alt="" draggable={false} /> : shortName(token.name)}</span>
          </div>
        );
      })}
      {corner && pointed && <div className="room drawn" style={place(areaBetween(corner, pointed, map))} />}
    </div>
  );
}
