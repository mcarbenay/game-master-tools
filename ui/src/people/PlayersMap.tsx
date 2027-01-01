import { areaStyle, gridStyle, shortName, tokenStyle } from './mapPlaces';
import type { ShownMap } from './types';
import { t } from '../i18n';

/** The map as the players see it, on the common screen and in the preview of the game master. */
export function PlayersMap({ map }: { map: ShownMap }) {
  const names = map.rooms.map((room) => room.name).join(', ');
  return (
    <div
      className={map.image ? 'vg-map board pictured' : 'vg-map board'}
      role="img"
      aria-label={names ? t`Carte : ${names}` : t`Carte`}
      style={gridStyle(map)}
    >
      {map.image && <img src={map.image} alt="" />}
      {map.rooms.map((room) => (
        <div key={room.id} className="vg-room is-visible" style={areaStyle(room)}>
          <div className="room-grid" style={{ backgroundSize: `${100 / (room.width * map.columns)}% ${100 / (room.height * map.rows)}%` }} />
          <span>{room.name}</span>
        </div>
      ))}
      {map.tokens.map((token) => (
        <div key={token.id} className="token" style={tokenStyle(token, map)}>
          <span className={token.player ? 'vg-pawn is-players' : 'vg-pawn'}>{shortName(token.name)}</span>
        </div>
      ))}
    </div>
  );
}
