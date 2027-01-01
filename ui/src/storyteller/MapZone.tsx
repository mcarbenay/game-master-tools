import { useState, type MouseEvent } from 'react';
import type { Send } from '../ambiance/useRemote';
import { areaStyle, gridStyle, shortName, tokenStyle } from '../people/mapPlaces';
import { PlayersMap } from '../people/PlayersMap';
import type { RoomState, ScreenMode } from '../people/types';
import type { MapsState, OpenMap } from '../table/types';
import { t } from '../i18n';

const modes: { id: ScreenMode; label: string }[] = [
  { id: 'map', label: t`Carte` },
  { id: 'scene', label: t`Illustration` },
  { id: 'join', label: t`QR code` },
  { id: 'black', label: t`Noir` },
];

/** Beyond, buttons would fill the screen. */
const MAX_BUTTONS = 5;

/** The map on the table, and what the players see. */
export function MapZone({ room, maps: { maps, open }, send }: { room: RoomState; maps: MapsState; send: Send }) {
  const [asPlayers, setAsPlayers] = useState(false);
  const [heldId, setHeldId] = useState<string | null>(null);
  const held = open?.tokens.find((token) => token.id === heldId);

  const choose = (id: string) => {
    setHeldId(null);
    void send('OpenMap', id);
  };

  const preview = (players: boolean) => {
    setHeldId(null);
    setAsPlayers(players);
  };

  const hint = () => {
    if (!open) return maps.length > 0 ? t`Choisis une carte pour la poser sur la table.` : t`Aucune carte ici. Elles se dessinent dans l'atelier.`;
    if (open.rooms.length === 0)
      return t`Cette carte n'a pas de pièces, donc les joueurs n'en voient rien. Dessine-les dans l'atelier.`;
    if (held) return t`Touche la case où placer ${held.name}.`;
    return asPlayers
      ? t`Voilà ce que les joueurs voient quand la carte est à l'écran.`
      : t`Touche une pièce pour la révéler ou la cacher, un pion pour le déplacer.`;
  };

  return (
    <section className="zone-body" aria-labelledby="zone-title">
      <div className="zone-head">
        <h2 id="zone-title">{t`Table virtuelle`}</h2>
        {maps.length > MAX_BUTTONS ? (
          <select className="vg-input" aria-label={t`Carte`} value={open?.id ?? ''} onChange={(event) => choose(event.target.value)}>
            <option value="" disabled>{t`Choisir une carte`}</option>
            {maps.map((map) => (
              <option key={map.id} value={map.id}>
                {map.name}
              </option>
            ))}
          </select>
        ) : (
          <div className="vg-group" role="group" aria-label={t`Carte`}>
            {maps.map((map) => (
              <button
                key={map.id}
                type="button"
                className="vg-button"
                aria-pressed={map.id === open?.id}
                onClick={() => choose(map.id)}
              >
                {map.name}
              </button>
            ))}
          </div>
        )}
      </div>
      {open && asPlayers && <PlayersMap map={open.players} />}
      {open && !asPlayers && (
        <MasterMap
          map={open}
          heldId={held?.id ?? null}
          onHold={setHeldId}
          onPlace={(x, y) => {
            setHeldId(null);
            void send('MoveToken', open.id, held!.id, x, y);
          }}
          onRoom={(id, visible) => void send('ShowRoom', open.id, id, visible)}
        />
      )}
      {!open && (
        <div className="vg-map">
          {room.scene?.image ? <img src={room.scene.image} alt={t`Illustration de la scène`} /> : <div className="vg-grid" />}
        </div>
      )}
      <p className="vg-quiet" role="status">
        {hint()}
      </p>
      {open?.image && !open.players.image && (
        <p className="notice">
          {t`Les joueurs voient les pièces sans l'image, que la table ne sait pas découper. Dans l'atelier, choisis une image JPEG, PNG ou WebP.`}
        </p>
      )}
      <div className="scene-bar">
        <div className="stack-tight">
          <h3 className="label">{t`Écran des joueurs`}</h3>
          <div className="vg-segments" role="group" aria-label={t`Écran des joueurs`}>
            {modes.map((mode) => (
              <button
                key={mode.id}
                type="button"
                className="vg-button"
                aria-pressed={room.screen === mode.id}
                disabled={mode.id === 'map' && !open}
                onClick={() => void send('SetScreen', mode.id)}
              >
                {mode.label}
              </button>
            ))}
          </div>
        </div>
        <fieldset className="stack-tight" disabled={!open}>
          <h3 className="label">{t`Aperçu sur cet écran`}</h3>
          <div className="vg-segments" role="group" aria-label={t`Aperçu sur cet écran`}>
            <button type="button" className="vg-button" aria-pressed={!asPlayers} onClick={() => preview(false)}>
              {t`MJ`}
            </button>
            <button type="button" className="vg-button" aria-pressed={asPlayers} onClick={() => preview(true)}>
              {t`Joueurs`}
            </button>
          </div>
        </fieldset>
      </div>
      {room.pictures.length > 0 && (
        <div className="stack-tight">
          <h3 className="label">{t`Images posées dessus`}</h3>
          <ul className="laid-pictures">
            {room.pictures.map(({ id, title, image, focused }) => (
              <li key={id} className="media">
                <img src={image} alt="" />
                <span>{title || t`Sans nom pour les joueurs`}</span>
                <button type="button" className="vg-button" onClick={() => void send('FocusPicture', focused ? null : id)}>
                  {focused ? t`Réduire` : t`Agrandir`}
                </button>
                <button type="button" className="vg-button" onClick={() => void send('HidePicture', id)}>
                  {t`Ne plus montrer`}
                </button>
              </li>
            ))}
          </ul>
          {room.pictures.length > 1 && (
            <button type="button" className="vg-button" onClick={() => void send('HidePicture', null)}>
              {t`Tout retirer de l'écran`}
            </button>
          )}
        </div>
      )}
    </section>
  );
}

interface MasterMapProps {
  map: OpenMap;
  /** The token being moved. */
  heldId: string | null;
  onHold: (id: string) => void;
  onPlace: (x: number, y: number) => void;
  onRoom: (id: string, visible: boolean) => void;
}

/** Everything on the map, hidden or not. */
function MasterMap({ map, heldId, onHold, onPlace, onRoom }: MasterMapProps) {
  const place = (event: MouseEvent<HTMLElement>) => {
    const box = event.currentTarget.getBoundingClientRect();
    onPlace((event.clientX - box.left) / box.width, (event.clientY - box.top) / box.height);
  };

  return (
    <div className={map.image ? 'vg-map board pictured' : 'vg-map board'} style={gridStyle(map)}>
      {map.image && <img src={map.image} alt="" draggable={false} />}
      {map.rooms.map((room) => (
        <button
          key={room.id}
          type="button"
          className={room.visible ? 'vg-room is-visible' : 'vg-room'}
          style={areaStyle(room)}
          aria-pressed={room.visible}
          aria-label={room.visible ? t`${room.name}, visible des joueurs` : t`${room.name}, cachée`}
          onClick={() => onRoom(room.id, !room.visible)}
        >
          <span>{room.visible ? room.name : t`${room.name} (invisible)`}</span>
        </button>
      ))}
      <div className="vg-grid" />
      {map.tokens.map((token) => (
        <button
          key={token.id}
          type="button"
          className={token.visible ? 'token' : 'token is-hidden'}
          style={tokenStyle(token, map)}
          title={token.name}
          aria-pressed={token.id === heldId}
          aria-label={token.visible ? t`Pion ${token.name}` : t`Pion ${token.name}, caché des joueurs`}
          onClick={() => onHold(token.id)}
        >
          <span className={`vg-pawn${token.player ? ' is-players' : ''}${token.id === heldId ? ' is-chosen' : ''}`}>
            {shortName(token.name)}
          </span>
        </button>
      ))}
      {heldId && <button type="button" className="board-target" aria-label={t`Choisir la case d'arrivée`} onClick={place} />}
    </div>
  );
}
