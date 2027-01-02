import { ItemDrawing } from './ItemDrawing';
import { areaStyle, gridStyle, tokenStyle, viewStyle } from './mapPlaces';
import { MarksLayer } from './MarksLayer';
import { Pawn } from './Pawn';
import type { MapMarks, ShownMap } from './types';
import { t } from '../i18n';

/** The map as the players see it, on the common screen and in the preview of the game master. */
export function PlayersMap({ map, marks }: { map: ShownMap; marks?: MapMarks }) {
  const names = map.rooms.map((room) => room.name).join(', ');
  return (
    <div
      className={map.image ? 'vg-map board pictured' : 'vg-map board'}
      role="img"
      aria-label={names ? t`Carte : ${names}` : t`Carte`}
      style={{ ...gridStyle(map), ...viewStyle(map.view) }}
    >
      {map.image && <img src={map.image} alt="" />}
      {map.rooms.map((room) => (
        <div key={room.id} className="vg-room is-visible" style={areaStyle(room)}>
          {!map.freehand && (
            <div className="room-grid" style={{ backgroundSize: `${100 / (room.width * map.columns)}% ${100 / (room.height * map.rows)}%` }} />
          )}
          <span>{room.name}</span>
        </div>
      ))}
      {(map.rooms.length === 0 || map.freehand) && <div className="vg-grid" />}
      {map.items.map((item) => (
        <div key={item.id} className="map-object" style={areaStyle(item)}>
          <ItemDrawing {...item} />
        </div>
      ))}
      {map.tokens.map((token) => (
        <div key={token.id} className="token" style={tokenStyle(token, map)}>
          <Pawn {...token} acting={token.id === map.fight?.activeId} />
        </div>
      ))}
      {marks && <MarksLayer marks={marks} map={map} />}
    </div>
  );
}
