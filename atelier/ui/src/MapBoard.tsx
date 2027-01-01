import { useEffect, useState, type CSSProperties, type PointerEvent } from 'react';
import { fileAddress, type GameMap, type MapPoint, type MapRoom } from './api';
import { areaBetween, cellAt, shortName, type Cell } from './mapGrid';
import { t } from './i18n';

/** One of the fixed tools, or the id of the token to place. */
export type MapTool = 'montrer' | 'piece' | 'depart' | (string & {});

interface Props {
  map: GameMap;
  /** Null when there is no picture to show. */
  imageId: string | null;
  tool: MapTool;
  onPress: (point: MapPoint) => void;
  onRoom: (from: Cell, to: Cell) => void;
}

const percent = (value: number) => `${value * 100}%`;
const place = (area: Pick<MapRoom, 'x' | 'y' | 'width' | 'height'>): CSSProperties => ({
  left: percent(area.x),
  top: percent(area.y),
  width: percent(area.width),
  height: percent(area.height),
});

export function MapBoard({ map, imageId, tool, onPress, onRoom }: Props) {
  const { columns, rows, rooms, tokens, start } = map;
  const [corner, setCorner] = useState<Cell | null>(null);
  const [pointed, setPointed] = useState<Cell | null>(null);
  const [beganNow, setBeganNow] = useState(false);
  useEffect(() => setCorner(null), [tool]);

  const pointUnder = (event: PointerEvent<HTMLElement>): MapPoint => {
    const box = event.currentTarget.getBoundingClientRect();
    return { x: (event.clientX - box.left) / box.width, y: (event.clientY - box.top) / box.height };
  };

  const press = (event: PointerEvent<HTMLElement>) => {
    if (event.button !== 0) return;
    const point = pointUnder(event);
    if (tool !== 'piece') return onPress(point);
    event.currentTarget.setPointerCapture(event.pointerId);
    const cell = cellAt(point, map);
    setPointed(cell);
    setBeganNow(!corner);
    if (!corner) setCorner(cell);
  };

  // Releasing on the cell of the first corner leaves the room open: the other corner comes with a second click.
  const release = (event: PointerEvent<HTMLElement>) => {
    if (tool !== 'piece' || !corner) return;
    const cell = cellAt(pointUnder(event), map);
    if (beganNow && cell.column === corner.column && cell.row === corner.row) return;
    onRoom(corner, cell);
    setCorner(null);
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
      onPointerMove={(event) => tool === 'piece' && corner && setPointed(cellAt(pointUnder(event), map))}
      onPointerUp={release}
      onPointerCancel={() => setCorner(null)}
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
      <div className={tool === 'depart' ? 'token players chosen' : 'token players'} style={place({ ...start, ...cellSize })}>
        <span>{t`PJ`}</span>
      </div>
      {tokens.map((token) => (
        <div key={token.id} className={tool === token.id ? 'token chosen' : 'token'} style={place({ ...token, ...cellSize })} title={token.name}>
          <span>{shortName(token.name)}</span>
        </div>
      ))}
      {corner && pointed && <div className="room drawn" style={place(areaBetween(corner, pointed, map))} />}
    </div>
  );
}
