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

interface Props {
  root: string;
  content: CampaignContent;
}

/** A session: its story first, then its scenes. */
export function SessionView({ root, content }: Props) {
  const [search] = useSearchParams();
  const { sessions, scenes } = content;
  const entry = sessions.entries.find((other) => other.document.id === search.get('session'));
  if (!entry) return <Redirect to={`${root}/univers`} replace />;

  const { document } = entry;
  const edit = (changes: Partial<Session>) => sessions.store.edit(document.id, changes);
  const scene = scenes.entries.find(
    (other) => other.document.id === search.get('scene') && other.document.sessionId === document.id,
  );

  return (
    <main className="columns">
      <section className="list" aria-label="Session">
        <label>
          Nom de la session
          <input value={document.name} maxLength={200} onChange={(event) => edit({ name: event.target.value })} />
        </label>
        <label>
          Date de la partie
          <input type="date" value={document.date ?? ''} onChange={(event) => edit({ date: event.target.value || null })} />
        </label>
        <label>
          Déroulement
          <select value={document.shape} onChange={(event) => edit({ shape: event.target.value as Session['shape'] })}>
            <option value="fil">Un fil : les scènes se suivent</option>
            <option value="plan">Un plan : les joueurs choisissent</option>
          </select>
        </label>
        <ul>
          <li>
            <Link href={`${root}/session?session=${document.id}`} aria-current={scene ? undefined : 'true'}>
              <strong>Le scénario</strong>
              <span className="quiet">Ce qui se passe vraiment</span>
            </Link>
          </li>
        </ul>
        <h2>Scènes</h2>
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
  const used = lore.documents.filter((item) => usedIds.has(item.id)).sort((a, b) => a.name.localeCompare(b.name, 'fr'));
  const order = inOrder(sessions.documents);
  const rank = order.findIndex((session) => session.id === document.id);

  const remove = () =>
    attempt(async () => {
      await sessions.store.remove(document.id);
      navigate(`${root}/univers`);
    });

  return (
    <section className="sheet" aria-label="Le scénario">
      <h1>Le scénario</h1>
      <SaveProblem store={sessions.store} entry={entry} />
      <TextEditor
        label="Ce qui se passe vraiment, pour le conteur"
        initialText={document.truth}
        lore={lore.documents}
        onChange={(truth) => edit({ truth })}
        onOpen={(id) => navigate(`${root}/univers?fiche=${id}`)}
      />
      <label>
        Ce que les joueurs savent en arrivant
        <textarea rows={3} value={document.knownToPlayers} onChange={(event) => edit({ knownToPlayers: event.target.value })} />
      </label>
      <label>
        Intention
        <textarea
          rows={2}
          value={document.intention}
          placeholder="Ce que cette session doit faire sentir ou obtenir"
          onChange={(event) => edit({ intention: event.target.value })}
        />
      </label>
      <div className="cited">
        <h2>Fiches de cette session</h2>
        {used.length === 0 && <span className="quiet">Aucune pour l’instant. Cite-les avec @ ici ou dans les scènes.</span>}
        {used.map((item) => (
          <Link key={item.id} href={`${root}/univers?fiche=${item.id}`}>
            {item.name}
          </Link>
        ))}
      </div>
      <div className="row">
        {order.length > 1 && (
          <>
            <button disabled={rank === 0} onClick={() => moveSession(sessions.store, order, document.id, rank - 1)}>
              Monter dans la liste
            </button>
            <button
              disabled={rank === order.length - 1}
              onClick={() => moveSession(sessions.store, order, document.id, rank + 1)}
            >
              Descendre dans la liste
            </button>
          </>
        )}
        {!confirming && (
          <button className="danger" onClick={() => (own.length ? setConfirming(true) : remove())}>
            Supprimer la session
          </button>
        )}
      </div>
      {confirming && (
        <div className="notice" role="alert">
          <p>
            Supprimer « {document.name} » et {own.length > 1 ? `ses ${own.length} scènes` : 'sa scène'} ?
          </p>
          <button className="danger" onClick={remove}>
            Supprimer
          </button>
          <button onClick={() => setConfirming(false)}>Garder</button>
        </div>
      )}
      {failed && <p role="alert">Le serveur ne répond pas. La session est toujours là.</p>}
    </section>
  );
}
