import { useEffect, useRef, useState, type FormEvent } from 'react';
import { fileAddress, thumbnailAddress, type GameMap, type LoreEntry, type MapItem, type MapPoint, type MapRoom, type MapToken, type PlacedItem, type Scene } from './api';
import { commonItems } from './commonItems';
import type { DocumentStore, Entry } from './documentStore';
import { ImageChoice } from './EntryImages';
import { SaveProblem, useAttempt } from './feedback';
import { ItemSheet } from './ItemSheet';
import { MapBoard, type MapTool } from './MapBoard';
import { areaBetween, cellAt, cornerAround, DEFAULT_RATIO, MAX_COLUMNS, newId, pointOf, roomAt, rowsFor, turned, type Cell } from './mapGrid';
import { SceneLinks } from './SceneLinks';
import type { CampaignMedias } from './useCampaignMedias';
import { locale, plural, t } from './i18n';

interface Props {
  entry: Entry<GameMap>;
  store: DocumentStore<GameMap>;
  medias: CampaignMedias;
  /** Offered for the tokens. */
  characters: LoreEntry[];
  /** Those of the campaign, for all its maps. */
  items: Entry<MapItem>[];
  itemStore: DocumentStore<MapItem>;
  scenes: Scene[];
  root: string;
  isNew: boolean;
}

export function MapSheet({ entry, store, medias, characters, items, itemStore, scenes, root, isNew }: Props) {
  const { document } = entry;
  const { rooms, tokens, columns, rows } = document;
  const [tool, setTool] = useState<MapTool>(rooms.length > 0 ? 'montrer' : 'piece');
  const [tokenName, setTokenName] = useState('');
  const [itemName, setItemName] = useState('');
  const [turns, setTurns] = useState(0);
  const [selectedId, setSelectedId] = useState<string | null>(null);
  const [editedId, setEditedId] = useState<string | null>(null);
  const [choosingImage, setChoosingImage] = useState(false);
  const [failed, attempt] = useAttempt();
  const [imageFailed, attemptImage] = useAttempt();
  const [itemFailed, attemptItem] = useAttempt();
  const nameField = useRef<HTMLInputElement>(null);
  const edit = (changes: Partial<GameMap>) => store.edit(document.id, changes);

  useEffect(() => {
    if (isNew) nameField.current?.select();
  }, [isNew]);

  const image = medias.entries.find((one) => one.document.id === document.imageId)?.document;
  const sortedItems = [...items].sort((a, b) => a.document.name.localeCompare(b.document.name, locale, { numeric: true }));
  const laid = items.find((one) => one.document.id === tool)?.document;
  const edited = items.find((one) => one.document.id === editedId);
  const selected = tool === 'objets' ? document.items.find((placed) => placed.id === selectedId) : undefined;
  const selectedItem = items.find((one) => one.document.id === selected?.itemId)?.document;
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
    } else if (laid) {
      const at = cornerAround(cellAt(point, document), turned(laid.shape, turns), document);
      edit({ items: [...document.items, { id: newId(), itemId: laid.id, ...at, turns, hidden: false }] });
    } else {
      edit({ tokens: tokens.map((token) => (token.id === tool ? { ...token, ...corner } : token)) });
    }
  };

  const addToken = (event: FormEvent) => {
    event.preventDefault();
    if (!tokenName.trim()) return;
    const name = tokenName.trim();
    const token: MapToken = {
      id: newId(),
      name,
      ...pointOf(cellAt({ x: 0.5, y: 0.5 }, document), document),
      entryId: characterNamed(name)?.id ?? null,
      hidden: false,
    };
    edit({ tokens: [...tokens, token] });
    setTokenName('');
    setTool(token.id);
  };

  /** « Goule 2 » stands for the entry « Goule ». */
  const characterNamed = (name: string) => {
    const same = (wanted: string) =>
      characters.find((entry) => entry.name.localeCompare(wanted, locale, { sensitivity: 'base' }) === 0);
    return same(name) ?? same(name.replace(/\s*\d+$/, ''));
  };

  // A token from before the entries were remembered only has its name, as on the table.
  const pawnOf = ({ entryId, name }: MapToken) => {
    const pawnId = (entryId ? characters.find((entry) => entry.id === entryId) : characterNamed(name))?.pawnId;
    return medias.entries.some(({ document: media }) => media.id === pawnId && media.path) ? pawnId! : null;
  };

  const editPlaced = (id: string, changes: Partial<PlacedItem>) =>
    edit({ items: document.items.map((placed) => (placed.id === id ? { ...placed, ...changes } : placed)) });

  const turnSelected = () => {
    if (!selected || !selectedItem) return;
    const before = turned(selectedItem.shape, selected.turns);
    const middle = cellAt(
      { x: selected.x + (Math.floor(before[0].length / 2) + 0.5) / columns, y: selected.y + (Math.floor(before.length / 2) + 0.5) / rows },
      document,
    );
    const next = (selected.turns + 1) % 4;
    editPlaced(selected.id, { turns: next, ...cornerAround(middle, turned(selectedItem.shape, next), document) });
  };

  const addItem = (event: FormEvent) => {
    event.preventDefault();
    const name = itemName.trim();
    if (!name) return;
    const model = commonItems.find((one) => one.name.localeCompare(name, locale, { sensitivity: 'base' }) === 0);
    void attemptItem(async () => {
      const item = await itemStore.create({ name, shape: model?.shape ?? ['#'], blocking: model?.blocking ?? true });
      setItemName('');
      setTurns(0);
      setTool(item.id);
      setEditedId(item.id);
    });
  };

  const changeImage = (imageId: string | null) =>
    attemptImage(async () => {
      const ratio = imageId ? await ratioOf(imageId) : DEFAULT_RATIO;
      edit({ imageId, rows: rowsFor(columns, ratio) });
      if (imageId) setChoosingImage(false);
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
          <MapBoard
            map={document}
            imageId={image?.path ? image.id : null}
            tool={tool}
            onPress={press}
            onRoom={addRoom}
            items={items.map((one) => one.document)}
            brush={laid ? { item: laid, turns } : null}
            selectedId={selected?.id ?? null}
            onSelect={setSelectedId}
            onMove={editPlaced}
            pawnOf={pawnOf}
          />
          <p className="quiet" role="status">
            {tool === 'montrer' && t`Clique sur une pièce pour décider si les joueurs la voient dès le départ.`}
            {tool === 'piece' && t`Fais glisser la souris d’un coin à l’autre de la pièce, ou clique sur les deux coins.`}
            {tool === 'depart' && t`Clique sur la case où les joueurs commencent.`}
            {moved && t`Clique sur la case où placer « ${moved.name} ».`}
            {laid && t`Clique sur chaque case où poser « ${laid.name} ».`}
            {tool === 'objets' && t`Fais glisser un objet pour le déplacer, ou clique dessus pour le tourner, le cacher ou le retirer.`}
          </p>
          {laid && (
            <div className="row">
              <button onClick={() => setTurns((turns + 1) % 4)}>{t`Tourner avant de poser`}</button>
              <button onClick={() => setEditedId(laid.id)}>{t`Modifier l’objet`}</button>
            </div>
          )}
          {selected && selectedItem && (
            <div className="row">
              <strong>{selectedItem.name}</strong>
              <button onClick={turnSelected}>{t`Tourner`}</button>
              <label className="inline">
                <input
                  type="checkbox"
                  checked={selected.hidden}
                  onChange={(event) => editPlaced(selected.id, { hidden: event.target.checked })}
                />
                {t`Caché aux joueurs au départ`}
              </label>
              <button onClick={() => edit({ items: document.items.filter((placed) => placed !== selected) })}>{t`Retirer de la carte`}</button>
              <button onClick={() => setEditedId(selectedItem.id)}>{t`Modifier l’objet`}</button>
            </div>
          )}
          {moved && (
            <label className="inline">
              <input
                type="checkbox"
                checked={moved.hidden ?? false}
                onChange={(event) =>
                  edit({ tokens: tokens.map((token) => (token === moved ? { ...token, hidden: event.target.checked } : token)) })
                }
              />
              {t`Caché aux joueurs au départ`}
            </label>
          )}
          {rooms.length === 0 && (
            <>
              <label className="inline">
                <input type="checkbox" checked={document.covered} onChange={(event) => edit({ covered: event.target.checked })} />
                {t`Toute la carte est cachée au départ`}
              </label>
              <p className="quiet">
                {document.covered
                  ? t`Pendant la partie, tu la dévoiles à la main, au pinceau ou en entourant une zone.`
                  : t`Sans pièces, les joueurs voient toute la carte d’un coup, sauf les pions et les objets cachés.`}
              </p>
            </>
          )}
          {edited && (
            <ItemSheet key={`${edited.document.id}:${edited.epoch}`} entry={edited} store={itemStore} medias={medias} onClose={() => setEditedId(null)} />
          )}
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
          <fieldset className="tools">
            <legend>{t`Image de fond`}</legend>
            {image?.path && <img className="map-background" src={thumbnailAddress(image.id)} alt={image.name} />}
            {image && !image.path && <span className="quiet">{t`${image.name} (fichier absent)`}</span>}
            {document.imageId && !image && <span className="quiet">{t`Image retirée de la campagne`}</span>}
            {!document.imageId && <span className="quiet">{t`Aucune, plan simple`}</span>}
            <div className="row">
              <button aria-expanded={choosingImage} onClick={() => setChoosingImage(!choosingImage)}>
                {choosingImage ? t`Fermer` : document.imageId ? t`Changer l’image` : t`Mettre une image`}
              </button>
              {document.imageId && <button onClick={() => void changeImage(null)}>{t`Retirer l’image`}</button>}
            </div>
            {choosingImage && <ImageChoice medias={medias} chosenId={document.imageId} onChoose={(id) => void changeImage(id)} />}
          </fieldset>
          <ColumnsField key={columns} columns={columns} onChange={changeColumns} />
          <ScaleField map={document} onChange={edit} />
          {document.walls.length + document.doors.length + document.lights.length > 0 && (
            <p className="quiet">
              {t`Gardés du fichier importé, pour plus tard :`}{' '}
              {[
                plural(document.walls.length, t`${document.walls.length} mur`, t`${document.walls.length} murs`),
                plural(document.doors.length, t`${document.doors.length} porte`, t`${document.doors.length} portes`),
                plural(document.lights.length, t`${document.lights.length} lumière`, t`${document.lights.length} lumières`),
              ].join(', ')}
            </p>
          )}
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
                {characters.map(({ id, name }) => (
                  <option key={id} value={name} />
                ))}
              </datalist>
              <button type="submit">{t`Ajouter`}</button>
            </form>
          </fieldset>

          <fieldset className="tools">
            <legend>{t`Objets à poser`}</legend>
            {document.items.length > 0 && toolButton('objets', t`Déplacer ou changer un objet posé`)}
            {sortedItems.map(({ document: item }) => (
              <div key={item.id} className="map-item">
                {toolButton(item.id, item.name || t`Sans nom`)}
                <button aria-label={t`Modifier ${item.name}`} aria-expanded={item.id === editedId} onClick={() => setEditedId(item.id)}>
                  …
                </button>
              </div>
            ))}
            <form className="map-item" onSubmit={addItem}>
              <input
                value={itemName}
                maxLength={200}
                list="objets"
                aria-label={t`Nom du nouvel objet`}
                placeholder={t`Nouvel objet`}
                onChange={(event) => setItemName(event.target.value)}
              />
              <datalist id="objets">
                {commonItems.map(({ name }) => (
                  <option key={name} value={name} />
                ))}
              </datalist>
              <button type="submit">{t`Ajouter`}</button>
            </form>
            {itemFailed && <p role="alert">{t`Le serveur ne répond pas. Réessaie.`}</p>}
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

/** What the ruler of the table counts with. */
function ScaleField({ map, onChange }: { map: GameMap; onChange: (changes: Partial<GameMap>) => void }) {
  const [text, setText] = useState(map.cellSize ? map.cellSize.toLocaleString(locale) : '');
  const apply = () => {
    const size = Number(text.replace(',', '.'));
    const cellSize = size > 0 && size <= 100_000 ? size : 0;
    setText(cellSize ? cellSize.toLocaleString(locale, { useGrouping: false }) : '');
    if (cellSize !== map.cellSize) onChange({ cellSize, unit: map.unit || 'm' });
  };
  return (
    <fieldset className="tools">
      <legend>{t`Une case mesure`}</legend>
      <div className="row">
        <input
          inputMode="decimal"
          value={text}
          size={5}
          placeholder="1,5"
          aria-label={t`Taille d’une case`}
          onChange={(event) => setText(event.target.value)}
          onBlur={apply}
          onKeyDown={(event) => {
            if (event.key === 'Enter') apply();
          }}
        />
        <input value={map.unit} size={5} maxLength={20} placeholder="m" aria-label={t`Unité`} onChange={(event) => onChange({ unit: event.target.value })} />
      </div>
      <span className="quiet">{t`Sans taille, la règle compte en cases.`}</span>
    </fieldset>
  );
}

/** Width over height, as the browser shows the image. */
async function ratioOf(imageId: string) {
  const image = new Image();
  image.src = fileAddress(imageId);
  await image.decode();
  return image.naturalWidth / image.naturalHeight;
}
