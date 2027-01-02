import { useState, type MouseEvent, type ReactNode } from 'react';
import type { Send } from '../ambiance/useRemote';
import { ItemDrawing } from '../people/ItemDrawing';
import { areaStyle, gridStyle, tokenStyle } from '../people/mapPlaces';
import { Pawn } from '../people/Pawn';
import { PlayersMap } from '../people/PlayersMap';
import type { RoomState, ScreenMode } from '../people/types';
import type { MapsState, OpenMap } from '../table/types';
import { t } from '../i18n';
import { FightPanel } from './FightPanel';
import { firstOptions, hints, ToolBar, ToolLayer, type ToolOptions } from './MapTools';
import { TokenPanel } from './TokenPanel';

const modes: { id: ScreenMode; label: string }[] = [
  { id: 'map', label: t`Carte` },
  { id: 'scene', label: t`Illustration` },
  { id: 'join', label: t`QR code` },
  { id: 'black', label: t`Noir` },
];

/** What the next touch on the map will place. For a new item, the id of what it is. */
interface Held {
  kind: 'token' | 'item' | 'new';
  id: string;
}

/** Beyond, buttons would fill the screen. */
const MAX_BUTTONS = 5;

/** The map on the table, and what the players see. */
export function MapZone({ room, maps: { maps, open, items, states }, send }: { room: RoomState; maps: MapsState; send: Send }) {
  const [asPlayers, setAsPlayers] = useState(false);
  const [held, setHeld] = useState<Held | null>(null);
  /** The cell touched, where an item leaves no room. */
  const [refused, setRefused] = useState<{ x: number; y: number; by: string } | null>(null);
  const [adding, setAdding] = useState(false);
  const [options, setOptions] = useState<ToolOptions>(firstOptions);
  const moving = options.tool === 'move';
  const token = held?.kind === 'token' ? open?.tokens.find((one) => one.id === held.id) : undefined;
  const item = held?.kind === 'item' ? open?.items.find((one) => one.id === held.id) : undefined;
  const added = held?.kind === 'new' ? items.find((one) => one.id === held.id) : undefined;
  const heldName = (token ?? item ?? added)?.name;

  const hold = (next: Held | null) => {
    setRefused(null);
    setHeld(next);
    if (next?.kind !== 'new') setAdding(false);
  };

  const place = (x: number, y: number) => {
    if (!open || !held) return;
    if (added) return void send('LayItem', open.id, added.id, x, y); // Still held: chairs come in numbers.
    if (item) {
      void send('MoveItem', open.id, item.id, x, y);
    } else if (token) {
      const by = blockerAt(open, x, y)?.name;
      if (by) return setRefused({ x, y, by });
      void send('MoveToken', open.id, token.id, x, y, false);
    }
    hold(null);
  };

  const choose = (id: string) => {
    hold(null);
    void send('OpenMap', id);
  };

  const preview = (players: boolean) => {
    hold(null);
    setAsPlayers(players);
  };

  const hint = () => {
    if (!open) return maps.length > 0 ? t`Choisis une carte pour la poser sur la table.` : t`Aucune carte ici. Elles se dessinent dans l'atelier.`;
    if (added) return t`Touche chaque case où poser ${added.name}.`;
    if (heldName) return t`Touche la case où placer ${heldName}.`;
    if (!asPlayers && options.tool !== 'move') return hints[options.tool];
    return asPlayers
      ? t`Voilà ce que les joueurs voient quand la carte est à l'écran.`
      : open.rooms.length === 0
        ? t`Cette carte n'a pas de pièces : les joueurs la voient en entier. Touche un pion ou un objet pour le déplacer ou le cacher.`
        : t`Touche une pièce pour la révéler ou la cacher, un pion ou un objet pour le déplacer.`;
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
      {open && !asPlayers && (
        <ToolBar
          key={open.id}
          map={open}
          options={options}
          onChange={(next) => {
            hold(null);
            setOptions(next);
          }}
          send={send}
        />
      )}
      {open && asPlayers && <PlayersMap map={open.players} />}
      {open && !asPlayers && (
        <MasterMap
          map={open}
          held={heldName ? held : null}
          onHold={hold}
          onPlace={place}
          onRoom={(id, visible) => void send('ShowRoom', open.id, id, visible)}
        >
          {!moving && <ToolLayer key={open.id} map={open} options={options} send={send} />}
        </MasterMap>
      )}
      {!open && (
        <div className="vg-map">
          {room.scene?.image ? <img src={room.scene.image} alt={t`Illustration de la scène`} /> : <div className="vg-grid" />}
        </div>
      )}
      <p className="vg-quiet" role="status">
        {hint()}
      </p>
      {open && token && refused && (
        <div className="notice" role="alert">
          <p>{t`${refused.by} prend cette case.`}</p>
          <div className="actions">
            <button
              type="button"
              className="vg-button"
              onClick={() => {
                void send('MoveToken', open.id, token.id, refused.x, refused.y, true);
                hold(null);
              }}
            >
              {t`Y placer ${token.name} quand même`}
            </button>
          </div>
        </div>
      )}
      {open && token && <TokenPanel key={token.id} mapId={open.id} token={token} states={states} fighting={(open.fight?.round ?? 0) > 0} send={send} onDone={() => hold(null)} />}
      {open && item && (
        <section className="card map-panel" aria-label={t`Objet ${item.name}`}>
          <div className="zone-head">
            <h3>{item.name}</h3>
            <div className="actions">
              <button type="button" className="vg-button" onClick={() => void send('TurnItem', open.id, item.id)}>
                {t`Tourner`}
              </button>
              <button type="button" className="vg-button" aria-pressed={item.hidden} onClick={() => void send('HideOnMap', open.id, item.id, !item.hidden)}>
                {t`Caché aux joueurs`}
              </button>
              <button
                type="button"
                className="vg-button is-danger"
                onClick={() => {
                  void send('RemoveItem', open.id, item.id);
                  hold(null);
                }}
              >
                {t`Retirer`}
              </button>
              <button type="button" className="vg-button is-primary" onClick={() => hold(null)}>
                {t`Terminé`}
              </button>
            </div>
          </div>
        </section>
      )}
      {open && !asPlayers && !token && !item && !added && (
        <FightPanel
          key={`fight-${open.id}`}
          map={open}
          send={send}
          onToken={(id) => {
            setOptions({ ...options, tool: 'move' });
            hold({ kind: 'token', id });
          }}
        />
      )}
      {open && !asPlayers && moving && items.length > 0 && !token && !item && (
        <div className="vg-group" role="group" aria-label={t`Objets à poser`}>
          <button
            type="button"
            className="vg-button"
            aria-expanded={adding}
            onClick={() => {
              hold(null);
              setAdding(!adding);
            }}
          >
            {adding ? t`Terminé` : t`Poser un objet`}
          </button>
          {adding &&
            items.map(({ id, name }) => (
              <button key={id} type="button" className="vg-button" aria-pressed={id === added?.id} onClick={() => hold({ kind: 'new', id })}>
                {name}
              </button>
            ))}
        </div>
      )}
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

/** What leaves no room in the cell under a point. */
const blockerAt = ({ items, columns, rows }: OpenMap, x: number, y: number) =>
  items.find(({ blocking, shape, x: left, y: top }) => {
    const column = Math.floor(x * columns) - Math.round(left * columns);
    const row = Math.floor(y * rows) - Math.round(top * rows);
    return blocking && shape[row]?.[column] === '#';
  });

interface MasterMapProps {
  map: OpenMap;
  held: Held | null;
  onHold: (held: Held) => void;
  onPlace: (x: number, y: number) => void;
  onRoom: (id: string, visible: boolean) => void;
  /** The tool in hand. */
  children: ReactNode;
}

/** Everything on the map, hidden or not. */
function MasterMap({ map, held, onHold, onPlace, onRoom, children }: MasterMapProps) {
  const place = (event: MouseEvent<HTMLElement>) => {
    const box = event.currentTarget.getBoundingClientRect();
    onPlace((event.clientX - box.left) / box.width, (event.clientY - box.top) / box.height);
  };

  return (
    <div className={`vg-map board${map.image ? ' pictured' : ''}${map.shade ? ' is-shaded' : ''}`} style={gridStyle(map)}>
      {map.image && <img src={map.image} alt="" draggable={false} />}
      {map.shade && <img src={map.shade} alt="" draggable={false} />}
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
      {map.items.map((item) => (
        <button
          key={item.id}
          type="button"
          className={`map-object${item.visible ? '' : ' is-hidden'}${item.id === held?.id ? ' is-chosen' : ''}`}
          style={areaStyle(item)}
          title={item.name}
          aria-pressed={item.id === held?.id}
          aria-label={item.visible ? t`Objet ${item.name}` : t`Objet ${item.name}, caché des joueurs`}
          onClick={() => onHold({ kind: 'item', id: item.id })}
        >
          <ItemDrawing {...item} />
        </button>
      ))}
      {map.tokens.map((token) => (
        <button
          key={token.id}
          type="button"
          className={token.visible ? 'token' : 'token is-hidden'}
          style={tokenStyle(token, map)}
          title={token.name}
          aria-pressed={token.id === held?.id}
          aria-label={token.visible ? t`Pion ${token.name}` : t`Pion ${token.name}, caché des joueurs`}
          onClick={() => onHold({ kind: 'token', id: token.id })}
        >
          <Pawn {...token} chosen={token.id === held?.id} acting={token.id === map.fight?.activeId} />
        </button>
      ))}
      {map.players.view && <div className="map-view" style={areaStyle(map.players.view)} />}
      {children}
      {held && <button type="button" className="board-target" aria-label={t`Choisir la case d'arrivée`} onClick={place} />}
    </div>
  );
}
