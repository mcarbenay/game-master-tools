import { useState } from 'react';
import { Link, Redirect, useLocation, useSearchParams } from 'wouter';
import type { Session } from './api';
import type { Entry } from './documentStore';
import { SaveProblem, useAttempt } from './feedback';
import { inOrder, loreIdsOf, moveSession } from './scenario';
import { SceneList } from './SceneList';
import { SceneSheet } from './SceneSheet';
import { mentionedIds } from './text';
import { TextEditor } from './TextEditor';
import type { CampaignContent } from './useCampaignContent';
import { locale, plural, t } from './i18n';

interface Props {
  root: string;
  content: CampaignContent;
}

/** A session: its story first, then its scenes. */
export function SessionView({ root, content }: Props) {
  const [search] = useSearchParams();
  const { sessions, scenes } = content;
  const entry = sessions.entries.find((other) => other.document.id === search.get('session'));
  if (!entry) return <Redirect to={`${root}/lore`} replace />;

  const { document } = entry;
  const edit = (changes: Partial<Session>) => sessions.store.edit(document.id, changes);
  const scene = scenes.entries.find(
    (other) => other.document.id === search.get('scene') && other.document.sessionId === document.id,
  );

  return (
    <main className="columns">
      <section className="list" aria-label={t`Session`}>
        <label>
          {t`Nom de la session`}
          <input value={document.name} maxLength={200} onChange={(event) => edit({ name: event.target.value })} />
        </label>
        <label>
          {t`Date de la partie`}
          <input type="date" value={document.date ?? ''} onChange={(event) => edit({ date: event.target.value || null })} />
        </label>
        <label>
          {t`Déroulement`}
          <select value={document.shape} onChange={(event) => edit({ shape: event.target.value as Session['shape'] })}>
            <option value="fil">{t`Un fil : les scènes se suivent`}</option>
            <option value="plan">{t`Un plan : les joueurs choisissent`}</option>
          </select>
        </label>
        <ul>
          <li>
            <Link href={`${root}/session?session=${document.id}`} aria-current={scene ? undefined : 'true'}>
              <strong>{t`Le scénario`}</strong>
              <span className="quiet">{t`Ce qui se passe vraiment`}</span>
            </Link>
          </li>
        </ul>
        <h2>{t`Scènes`}</h2>
        <SceneList root={root} content={content} sessionId={document.id} openedId={scene?.document.id ?? null} />
      </section>
      {scene ? (
        <SceneSheet key={`${scene.document.id}:${scene.epoch}`} root={root} entry={scene} content={content} />
      ) : (
        <StorySheet key={`${document.id}:${entry.epoch}`} root={root} entry={entry} content={content} />
      )}
    </main>
  );
}

function StorySheet({ root, entry, content }: Props & { entry: Entry<Session> }) {
  const { document } = entry;
  const { sessions, scenes, lore } = content;
  const [, navigate] = useLocation();
  const [confirming, setConfirming] = useState(false);
  const [failed, attempt] = useAttempt();
  const edit = (changes: Partial<Session>) => sessions.store.edit(document.id, changes);

  const own = scenes.documents.filter((scene) => scene.sessionId === document.id);
  const usedIds = new Set([...mentionedIds(document.truth), ...own.flatMap((scene) => [...loreIdsOf(scene)])]);
  const used = lore.documents.filter((item) => usedIds.has(item.id)).sort((a, b) => a.name.localeCompare(b.name, locale));
  const order = inOrder(sessions.documents);
  const rank = order.findIndex((session) => session.id === document.id);

  const remove = () =>
    attempt(async () => {
      await sessions.store.remove(document.id);
      navigate(`${root}/lore`);
    });

  return (
    <section className="sheet" aria-label={t`Le scénario`}>
      <h1>{t`Le scénario`}</h1>
      <SaveProblem store={sessions.store} entry={entry} />
      <TextEditor
        label={t`Ce qui se passe vraiment, pour le conteur`}
        initialText={document.truth}
        lore={lore.documents}
        onChange={(truth) => edit({ truth })}
        onOpen={(id) => navigate(`${root}/lore?entry=${id}`)}
      />
      <label>
        {t`Ce que les joueurs savent en arrivant`}
        <textarea rows={3} value={document.knownToPlayers} onChange={(event) => edit({ knownToPlayers: event.target.value })} />
      </label>
      <label>
        {t`Intention`}
        <textarea
          rows={2}
          value={document.intention}
          placeholder={t`Ce que cette session doit faire sentir ou obtenir`}
          onChange={(event) => edit({ intention: event.target.value })}
        />
      </label>
      <div className="cited">
        <h2>{t`Fiches de cette session`}</h2>
        {used.length === 0 && <span className="quiet">{t`Aucune pour l’instant. Cite-les avec @ ici ou dans les scènes.`}</span>}
        {used.map((item) => (
          <Link key={item.id} href={`${root}/lore?entry=${item.id}`}>
            {item.name}
          </Link>
        ))}
      </div>
      <div className="row">
        {order.length > 1 && (
          <>
            <button disabled={rank === 0} onClick={() => moveSession(sessions.store, order, document.id, rank - 1)}>
              {t`Monter dans la liste`}
            </button>
            <button
              disabled={rank === order.length - 1}
              onClick={() => moveSession(sessions.store, order, document.id, rank + 1)}
            >
              {t`Descendre dans la liste`}
            </button>
          </>
        )}
        {!confirming && (
          <button className="danger" onClick={() => (own.length ? setConfirming(true) : remove())}>
            {t`Supprimer la session`}
          </button>
        )}
      </div>
      {confirming && (
        <div className="notice" role="alert">
          <p>
            {plural(
              own.length,
              t`Supprimer « ${document.name} » et sa scène ?`,
              t`Supprimer « ${document.name} » et ses ${own.length} scènes ?`,
            )}
          </p>
          <button className="danger" onClick={remove}>
            {t`Supprimer`}
          </button>
          <button onClick={() => setConfirming(false)}>{t`Garder`}</button>
        </div>
      )}
      {failed && <p role="alert">{t`Le serveur ne répond pas. La session est toujours là.`}</p>}
    </section>
  );
}
