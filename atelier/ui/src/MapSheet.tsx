import { useEffect, useRef, useState, type FormEvent } from 'react';
import { Link } from 'wouter';
import { fileAddress, type GameMap, type MapPoint, type MapRoom, type Media, type Scene } from './api';
import type { DocumentStore, Entry } from './documentStore';
import { SaveProblem, useAttempt } from './feedback';
import { MapBoard, type MapTool } from './MapBoard';
import { areaBetween, cellAt, DEFAULT_RATIO, MAX_COLUMNS, newId, pointOf, roomAt, rowsFor, type Cell } from './mapGrid';
import { SceneLinks } from './SceneLinks';
import { locale, t } from './i18n';

interface Props {
  entry: Entry<GameMap>;
  store: DocumentStore<GameMap>;
  images: Media[];
  /** Names offered for the tokens. */
  characters: string[];
  scenes: Scene[];
  root: string;
  isNew: boolean;
}

export function MapSheet({ entry, store, images, characters, scenes, root, isNew }: Props) {
  const { document } = entry;
  const { rooms, tokens, columns, rows } = document;
  const [tool, setTool] = useState<MapTool>(rooms.length > 0 ? 'montrer' : 'piece');
  const [tokenName, setTokenName] = useState('');
  const [failed, attempt] = useAttempt();
  const [imageFailed, attemptImage] = useAttempt();
  const nameField = useRef<HTMLInputElement>(null);
  const edit = (changes: Partial<GameMap>) => store.edit(document.id, changes);

  useEffect(() => {
    if (isNew) nameField.current?.select();
  }, [isNew]);

  const image = images.find((media) => media.id === document.imageId);
  const sortedImages = [...images].sort((a, b) => a.name.localeCompare(b.name, locale, { numeric: true }));
  const moved = tokens.find((token) => token.id === tool);

  const editRoom = (id: string, changes: Partial<MapRoom>) =>
    edit({ rooms: rooms.map((room) => (room.id === id ? { ...room, ...changes } : room)) });

  const addRoom = (from: Cell, to: Cell) => {
    const room = { id: newId(), name: t`Pièce ${rooms.length + 1}`, ...areaBetween(from, to, document), visible: false };
    edit({ rooms: [...rooms, room] });
  };

  const press = (point: MapPoint) => {
    const corner = pointOf(cellAt(point, document), document);
    if (tool === 'montrer') {
      const room = roomAt(rooms, point);
      if (room) editRoom(room.id, { visible: !room.visible });
    } else if (tool === 'depart') {
      edit({ start: corner });
    } else {
      edit({ tokens: tokens.map((token) => (token.id === tool ? { ...token, ...corner } : token)) });
    }
  };

  const addToken = (event: FormEvent) => {
    event.preventDefault();
    if (!tokenName.trim()) return;
    const token = { id: newId(), name: tokenName.trim(), ...pointOf(cellAt({ x: 0.5, y: 0.5 }, document), document) };
    edit({ tokens: [...tokens, token] });
    setTokenName('');
    setTool(token.id);
  };

  const changeImage = (imageId: string) =>
    attemptImage(async () => {
      const ratio = imageId ? await ratioOf(imageId) : DEFAULT_RATIO;
      edit({ imageId: imageId || null, rows: rowsFor(columns, ratio) });
    });

  const changeColumns = (wanted: number) =>
    attemptImage(async () => {
      const ratio = image?.path ? await ratioOf(image.id) : document.imageId ? columns / rows : DEFAULT_RATIO;
      edit({ columns: wanted, rows: rowsFor(wanted, ratio) });
    });

  const toolButton = (value: MapTool, label: string) => (
    <button key={value} aria-pressed={tool === value} onClick={() => setTool(value)}>
      {label}
    </button>
  );

  return (
    <>
      <SaveProblem store={store} entry={entry} />
      <div className="map">
        <div className="map-area">
          <MapBoard map={document} imageId={image?.path ? image.id : null} tool={tool} onPress={press} onRoom={addRoom} />
          <p className="quiet" role="status">
            {tool === 'montrer' && t`Clique sur une pièce pour décider si les joueurs la voient dès le départ.`}
            {tool === 'piece' && t`Fais glisser la souris d’un coin à l’autre de la pièce, ou clique sur les deux coins.`}
            {tool === 'depart' && t`Clique sur la case où les joueurs commencent.`}
            {moved && t`Clique sur la case où placer « ${moved.name} ».`}
          </p>
        </div>
        <aside className="map-side" aria-label={t`Réglages de la carte`}>
          <label>
            {t`Nom`}
            <input
              ref={nameField}
              value={document.name}
              maxLength={200}
              onChange={(event) => edit({ name: event.target.value })}
            />
          </label>
          <label>
            {t`Image de fond`}
            <select value={document.imageId ?? ''} onChange={(event) => changeImage(event.target.value)}>
              <option value="">{t`Aucune, plan simple`}</option>
              {document.imageId && !image && <option value={document.imageId}>{t`Image retirée de la campagne`}</option>}
              {sortedImages.map((media) => (
                <option key={media.id} value={media.id} disabled={!media.path}>
                  {media.path ? media.name : t`${media.name} (fichier absent)`}
                </option>
              ))}
            </select>
          </label>
          {images.length === 0 && (
            <Link href={`${root}/media`} className="text-link start">
              {t`Ajouter des images à la campagne`}
            </Link>
          )}
          <ColumnsField key={columns} columns={columns} onChange={changeColumns} />
          {imageFailed && <p role="alert">{t`Impossible de lire cette image. Réessaie.`}</p>}

          <fieldset className="tools">
            <legend>{t`Outil`}</legend>
            {toolButton('montrer', t`Montrer ou cacher une pièce`)}
            {toolButton('piece', t`Dessiner une pièce`)}
          </fieldset>

          <fieldset className="tools">
            <legend>{t`Pions à placer`}</legend>
            {toolButton('depart', t`Départ des joueurs`)}
            {tokens.map((token) => (
              <div key={token.id} className="map-item">
                {toolButton(token.id, token.name)}
                <button
                  aria-label={t`Supprimer le pion ${token.name}`}
                  onClick={() => {
                    edit({ tokens: tokens.filter((other) => other !== token) });
                    if (tool === token.id) setTool('montrer');
                  }}
                >
                  ×
                </button>
              </div>
            ))}
            <form className="map-item" onSubmit={addToken}>
              <input
                value={tokenName}
                maxLength={200}
                list="personnages"
                aria-label={t`Nom du nouveau pion`}
                placeholder={t`Nouveau pion`}
                onChange={(event) => setTokenName(event.target.value)}
              />
              <datalist id="personnages">
                {characters.map((name) => (
                  <option key={name} value={name} />
                ))}
              </datalist>
              <button type="submit">{t`Ajouter`}</button>
            </form>
          </fieldset>

          <fieldset className="tools">
            <legend>{t`Pièces`}</legend>
            {rooms.length === 0 && <span className="quiet">{t`Aucune pour l’instant`}</span>}
            {rooms.map((room) => (
              <div key={room.id} className="map-item">
                <input
                  value={room.name}
                  maxLength={200}
                  aria-label={t`Nom de la pièce`}
                  onChange={(event) => editRoom(room.id, { name: event.target.value })}
                />
                <label className="inline">
                  <input
                    type="checkbox"
                    checked={room.visible}
                    aria-label={t`${room.name} visible au départ`}
                    onChange={(event) => editRoom(room.id, { visible: event.target.checked })}
                  />
                  {t`Visible`}
                </label>
                <button
                  aria-label={t`Supprimer la pièce ${room.name}`}
                  onClick={() => edit({ rooms: rooms.filter((other) => other !== room) })}
                >
                  ×
                </button>
              </div>
            ))}
          </fieldset>

          <SceneLinks scenes={scenes} root={root} />
          <button className="danger start" onClick={() => attempt(() => store.remove(document.id))}>
            {t`Supprimer la carte`}
          </button>
          {failed && <p role="alert">{t`Le serveur ne répond pas. La carte est toujours là.`}</p>}
        </aside>
      </div>
    </>
  );
}

/** Applied once the number is complete: 2, then 24, would change the grid twice. */
function ColumnsField({ columns, onChange }: { columns: number; onChange: (columns: number) => void }) {
  const [text, setText] = useState(String(columns));
  const apply = () => {
    const wanted = Math.min(MAX_COLUMNS, Math.max(2, Math.round(Number(text)) || columns));
    setText(String(wanted));
    if (wanted !== columns) onChange(wanted);
  };
  return (
    <label>
      {t`Cases en largeur`}
      <input
        type="number"
        min={2}
        max={MAX_COLUMNS}
        value={text}
        onChange={(event) => setText(event.target.value)}
        onBlur={apply}
        onKeyDown={(event) => {
          if (event.key === 'Enter') apply();
        }}
      />
      <span className="quiet">{t`Si l’image a déjà un quadrillage, compte ses cases.`}</span>
    </label>
  );
}

/** Width over height, as the browser shows the image. */
async function ratioOf(imageId: string) {
  const image = new Image();
  image.src = fileAddress(imageId);
  await image.decode();
  return image.naturalWidth / image.naturalHeight;
}
