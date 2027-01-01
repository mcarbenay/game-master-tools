import { useState } from 'react';
import { Link, useLocation } from 'wouter';
import { useAttempt } from './feedback';
import { DRAGGED_SCENE, formatDate, inOrder, lastPosition, missingIn, moveScene } from './scenario';
import type { CampaignContent } from './useCampaignContent';
import { plural, t } from './i18n';

interface Props {
  root: string;
  content: CampaignContent;
  openedId: string | null;
}

/** The sessions in the side menu. A scene can be dropped on them. */
export function SessionRail({ root, content, openedId }: Props) {
  const { sessions, scenes } = content;
  const [, navigate] = useLocation();
  const [overId, setOverId] = useState<string | null>(null);
  const [failed, attempt] = useAttempt();
  const stateOf = useSessionState(content);

  const create = () =>
    attempt(async () => {
      const session = await sessions.store.create({
        name: t`Session ${sessions.documents.length + 1}`,
        position: lastPosition(sessions.documents),
      });
      navigate(`${root}/session?session=${session.id}`);
    });

  return (
    <>
      <div className="heading">
        <h2>{t`Sessions`}</h2>
        <button onClick={create} aria-label={t`Nouvelle session`} title={t`Nouvelle session`}>
          +
        </button>
      </div>
      {failed && <p role="alert">{t`Le serveur ne répond pas. Réessaie.`}</p>}
      {inOrder(sessions.documents).map((session) => {
        const { label, tone } = stateOf(session.id);
        return (
          <Link
            key={session.id}
            href={`${root}/session?session=${session.id}`}
            aria-current={session.id === openedId ? 'page' : undefined}
            className={session.id === overId ? 'session over' : 'session'}
            onDragOver={(event) => {
              if (!event.dataTransfer.types.includes(DRAGGED_SCENE)) return;
              event.preventDefault();
              setOverId(session.id);
            }}
            onDragLeave={() => setOverId(null)}
            onDrop={(event) => {
              event.preventDefault();
              setOverId(null);
              const sceneId = event.dataTransfer.getData(DRAGGED_SCENE);
              if (!sceneId) return;
              moveScene(scenes.store, scenes.documents, sceneId, session.id, Infinity);
              navigate(`${root}/session?session=${session.id}&scene=${sceneId}`);
            }}
          >
            <span>{session.name.trim() || t`Sans nom`}</span>
            <span className={tone}>
              {label}
              {session.date && `, ${formatDate(session.date)}`}
            </span>
          </Link>
        );
      })}
    </>
  );
}

function useSessionState({ scenes, ambiances, maps, medias }: CampaignContent) {
  const ambianceIds = new Set(ambiances.documents.map((ambiance) => ambiance.id));
  const imageIds = new Set(medias.entries.map((entry) => entry.document.id));
  const mapIds = new Set(maps.documents.map((map) => map.id));
  return (sessionId: string) => {
    const own = scenes.documents.filter((scene) => scene.sessionId === sessionId);
    const unfinished = own.filter((scene) => missingIn(scene, ambianceIds, imageIds, mapIds).length > 0).length;
    if (own.length === 0) return { label: t`Aucune scène`, tone: 'quiet' };
    if (unfinished > 0) return { label: plural(unfinished, t`${unfinished} scène à compléter`, t`${unfinished} scènes à compléter`), tone: 'warn' };
    return { label: t`Prête`, tone: 'ready' };
  };
}
