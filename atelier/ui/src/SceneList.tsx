import { useState, type FormEvent } from 'react';
import { Link, useLocation } from 'wouter';
import type { Scene } from './api';
import { useAttempt } from './feedback';
import { DRAGGED_SCENE, inOrder, lastPosition, missingIn, moveScene, sceneAddress } from './scenario';
import type { CampaignContent } from './useCampaignContent';
import { t } from './i18n';

interface Props {
  root: string;
  content: CampaignContent;
  /** Null for the generic steps. */
  sessionId: string | null;
  openedId: string | null;
}

export function SceneList({ root, content, sessionId, openedId }: Props) {
  const { scenes, ambiances, maps, medias } = content;
  const [, navigate] = useLocation();
  const [name, setName] = useState('');
  const [overId, setOverId] = useState<string | null>(null);
  const [failed, attempt] = useAttempt();

  const own = inOrder(scenes.documents.filter((scene) => scene.sessionId === sessionId));
  const ambianceIds = new Set(ambiances.documents.map((ambiance) => ambiance.id));
  const imageIds = new Set(medias.entries.map((entry) => entry.document.id));
  const mapIds = new Set(maps.documents.map((map) => map.id));
  const move = (id: string, index: number) => moveScene(scenes.store, scenes.documents, id, sessionId, index);

  const create = (event: FormEvent) => {
    event.preventDefault();
    if (!name.trim()) return;
    attempt(async () => {
      const scene = await scenes.store.create({ name, sessionId, position: lastPosition(own) });
      setName('');
      navigate(sceneAddress(root, scene));
    });
  };

  const stateOf = (scene: Scene) => {
    const missing = missingIn(scene, ambianceIds, imageIds, mapIds);
    return missing.length > 0 ? (
      <span className="warn">{t`Manque : ${missing.join(', ')}`}</span>
    ) : (
      <span className="ready">{t`Prête`}</span>
    );
  };

  return (
    <>
      <ul className="scenes">
        {own.map((scene, index) => (
          <li
            key={scene.id}
            className={overId === scene.id ? 'over' : undefined}
            onDragOver={(event) => {
              if (!event.dataTransfer.types.includes(DRAGGED_SCENE)) return;
              event.preventDefault();
              setOverId(scene.id);
            }}
            onDragLeave={() => setOverId(null)}
            onDrop={(event) => {
              event.preventDefault();
              setOverId(null);
              const id = event.dataTransfer.getData(DRAGGED_SCENE);
              if (id && id !== scene.id) move(id, index);
            }}
          >
            <Link
              href={sceneAddress(root, scene)}
              aria-current={scene.id === openedId ? 'true' : undefined}
              draggable
              onDragStart={(event) => event.dataTransfer.setData(DRAGGED_SCENE, scene.id)}
            >
              <strong>{scene.name.trim() || t`Sans nom`}</strong>
              {stateOf(scene)}
            </Link>
            <span className="order">
              <button disabled={index === 0} onClick={() => move(scene.id, index - 1)} aria-label={t`Monter ${scene.name}`}>
                ↑
              </button>
              <button
                disabled={index === own.length - 1}
                onClick={() => move(scene.id, index + 1)}
                aria-label={t`Descendre ${scene.name}`}
              >
                ↓
              </button>
            </span>
          </li>
        ))}
      </ul>
      <form className="row" onSubmit={create}>
        <input
          value={name}
          maxLength={200}
          onChange={(event) => setName(event.target.value)}
          aria-label={sessionId ? t`Nom de la nouvelle scène` : t`Nom de la nouvelle étape`}
          placeholder={sessionId ? t`Nouvelle scène` : t`Nouvelle étape`}
        />
        <button type="submit">{t`Ajouter`}</button>
      </form>
      {failed && <p role="alert">{t`Le serveur ne répond pas. Réessaie.`}</p>}
    </>
  );
}
