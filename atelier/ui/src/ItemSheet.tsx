import { useState } from 'react';
import { fileAddress, type MapItem } from './api';
import type { DocumentStore, Entry } from './documentStore';
import { ImageChoice } from './EntryImages';
import { SaveProblem, useAttempt } from './feedback';
import { ItemDrawing } from './ItemDrawing';
import { trimmed } from './mapGrid';
import type { CampaignMedias } from './useCampaignMedias';
import { t } from './i18n';

const MAX_SIDE = 8;

interface Props {
  entry: Entry<MapItem>;
  store: DocumentStore<MapItem>;
  medias: CampaignMedias;
  onClose: () => void;
}

/** What an item is, the same on every map: its shape, its picture, and whether one can stand there. */
export function ItemSheet({ entry, store, medias, onClose }: Props) {
  const { document: item } = entry;
  const [choosing, setChoosing] = useState(false);
  const [failed, attempt] = useAttempt();
  const edit = (changes: Partial<MapItem>) => store.edit(item.id, changes);

  // One more column and one more row than it takes, to make it larger.
  const side = (length: number) => Math.min(MAX_SIDE, Math.max(4, length + 1));
  const columns = side(item.shape[0].length);
  const rows = Array.from({ length: side(item.shape.length) }, (_, row) => (item.shape[row] ?? '').padEnd(columns, '.'));

  const toggle = (column: number, row: number) => {
    const next = rows.map((cells, index) =>
      index === row ? cells.slice(0, column) + (cells[column] === '#' ? '.' : '#') + cells.slice(column + 1) : cells,
    );
    const shape = trimmed(next);
    if (shape) edit({ shape });
  };

  return (
    <section className="item-sheet" aria-label={t`Objet ${item.name}`}>
      <SaveProblem store={store} entry={entry} />
      <div className="row spread">
        <h2>{item.name || t`Sans nom`}</h2>
        <button onClick={onClose}>{t`Fermer`}</button>
      </div>
      <div className="item-columns">
        <div className="stack">
          <label>
            {t`Nom`}
            <input value={item.name} maxLength={200} onChange={(event) => edit({ name: event.target.value })} />
          </label>
          <label className="inline">
            <input type="checkbox" checked={!item.blocking} onChange={(event) => edit({ blocking: !event.target.checked })} />
            {t`Traversable : un pion peut se mettre dessus`}
          </label>
          <div className="row">
            <button aria-expanded={choosing} onClick={() => setChoosing(!choosing)}>
              {item.imageId ? t`Changer l’image` : t`Mettre une image`}
            </button>
            {item.imageId && <button onClick={() => edit({ imageId: null })}>{t`Retirer l’image`}</button>}
          </div>
          <p className="quiet">{t`Vue de dessus, sur un fond transparent si possible. Sans image, la carte montre sa forme.`}</p>
        </div>
        <div className="stack">
          <span>{t`Cases occupées`}</span>
          <div className="shape-cells" style={{ gridTemplateColumns: `repeat(${columns}, 34px)` }}>
            {rows.flatMap((cells, row) =>
              [...cells].map((cell, column) => (
                <button
                  key={`${column}:${row}`}
                  aria-pressed={cell === '#'}
                  aria-label={t`Colonne ${column + 1}, ligne ${row + 1}`}
                  onClick={() => toggle(column, row)}
                />
              )),
            )}
          </div>
        </div>
        <div className="stack">
          <span>{t`Sur la carte`}</span>
          <div className="item-preview" style={{ width: 48 * item.shape[0].length, height: 48 * item.shape.length }}>
            <ItemDrawing
              shape={item.shape}
              turns={0}
              image={item.imageId && fileAddress(item.imageId)}
              name={item.name}
              blocking={item.blocking}
            />
          </div>
        </div>
      </div>
      {choosing && (
        <ImageChoice
          medias={medias}
          chosenId={item.imageId}
          onChoose={(imageId) => {
            edit({ imageId });
            if (imageId) setChoosing(false);
          }}
        />
      )}
      <button
        className="danger start"
        onClick={() =>
          attempt(async () => {
            await store.remove(item.id);
            onClose();
          })
        }
      >
        {t`Supprimer l’objet de toutes les cartes`}
      </button>
      {failed && <p role="alert">{t`Le serveur ne répond pas. Réessaie.`}</p>}
    </section>
  );
}
