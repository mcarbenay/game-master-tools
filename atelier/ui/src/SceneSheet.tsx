import { Link, useLocation } from 'wouter';
import { thumbnailAddress, type Scene } from './api';
import type { Entry } from './documentStore';
import { SaveProblem, useAttempt } from './feedback';
import { inOrder, moveScene, sceneAddress } from './scenario';
import { TextEditor } from './TextEditor';
import { mentionedIds } from './text';
import type { CampaignContent } from './useCampaignContent';

interface Props {
  root: string;
  entry: Entry<Scene>;
  content: CampaignContent;
}

/** Give it a key made of the id and the epoch, like every page with a text. */
export function SceneSheet({ root, entry, content }: Props) {
  const { document } = entry;
  const { lore, ambiances, maps, sessions, scenes, medias } = content;
  const [, navigate] = useLocation();
  const [failed, attempt] = useAttempt();
  const edit = (changes: Partial<Scene>) => scenes.store.edit(document.id, changes);

  const images = medias.entries.map((item) => item.document).filter((media) => media.kind === 'image');
  const image = images.find((media) => media.id === document.imageId);
  const session = sessions.documents.find((other) => other.id === document.sessionId);
  const siblings = inOrder(scenes.documents.filter((other) => other.sessionId === document.sessionId && other.id !== document.id));
  const byName = <T extends { name: string }>(list: T[]) => [...list].sort((a, b) => a.name.localeCompare(b.name, 'fr'));

  const mentioned = mentionedIds(document.text);
  const used = byName(lore.documents.filter((item) => mentioned.has(item.id) || document.loreIds.includes(item.id)));
  const unused = byName(lore.documents.filter((item) => !used.includes(item)));

  const changeSession = (value: string) => {
    const sessionId = value || null;
    moveScene(scenes.store, scenes.documents, document.id, sessionId, Infinity);
    navigate(sceneAddress(root, { ...document, sessionId }));
  };
  const remove = () =>
    attempt(async () => {
      await scenes.store.remove(document.id);
      navigate(session ? `${root}/session?session=${session.id}` : `${root}/etapes`);
    });

  return (
    <section className="sheet" aria-label="Scène ouverte">
      <SaveProblem store={scenes.store} entry={entry} />
      <div className="row">
        <label className="grow">
          Nom
          <input value={document.name} maxLength={200} onChange={(event) => edit({ name: event.target.value })} />
        </label>
        <label>
          Rangée dans
          <select value={document.sessionId ?? ''} onChange={(event) => changeSession(event.target.value)}>
            {inOrder(sessions.documents).map((other) => (
              <option key={other.id} value={other.id}>
                {other.name}
              </option>
            ))}
            <option value="">Étapes génériques</option>
          </select>
        </label>
      </div>
      <TextEditor
        label="Ce qui se passe"
        initialText={document.text}
        lore={lore.documents}
        onChange={(text) => edit({ text })}
        onOpen={(id) => navigate(`${root}/univers?fiche=${id}`)}
      />
      <label>
        À ne pas oublier, un par ligne
        <textarea rows={3} value={document.reminders} onChange={(event) => edit({ reminders: event.target.value })} />
      </label>

      <div className="cited">
        <h2>Fiches utiles ici</h2>
        {used.map((item) => (
          <span key={item.id} className="chip">
            <Link href={`${root}/univers?fiche=${item.id}`}>{item.name}</Link>
            {!mentioned.has(item.id) && (
              <button
                onClick={() => edit({ loreIds: document.loreIds.filter((id) => id !== item.id) })}
                aria-label={`Retirer ${item.name}`}
              >
                ×
              </button>
            )}
          </span>
        ))}
        {unused.length > 0 && (
          <select
            className="add"
            aria-label="Ajouter une fiche"
            value=""
            onChange={(event) => edit({ loreIds: [...document.loreIds, event.target.value] })}
          >
            <option value="">Ajouter…</option>
            {unused.map((item) => (
              <option key={item.id} value={item.id}>
                {item.name}
              </option>
            ))}
          </select>
        )}
      </div>

      {session?.shape === 'plan' && (
        <fieldset>
          <legend>De là, les joueurs peuvent aller à</legend>
          <div className="toolbar">
            {siblings.map((other) => {
              const on = document.nextIds.includes(other.id);
              return (
                <button
                  key={other.id}
                  aria-pressed={on}
                  onClick={() =>
                    edit({
                      nextIds: on ? document.nextIds.filter((id) => id !== other.id) : [...document.nextIds, other.id],
                    })
                  }
                >
                  {other.name}
                </button>
              );
            })}
          </div>
          {siblings.length === 0 && <span className="quiet">Ajoute d’autres scènes à cette session.</span>}
          <p className="quiet">Les étapes génériques restent toujours possibles.</p>
        </fieldset>
      )}

      <div className="row">
        <label className="grow">
          Ambiance
          <select value={document.ambianceId ?? ''} onChange={(event) => edit({ ambianceId: event.target.value || null })}>
            <option value="">Aucune</option>
            {byName(ambiances.documents).map((ambiance) => (
              <option key={ambiance.id} value={ambiance.id}>
                {ambiance.name}
              </option>
            ))}
          </select>
        </label>
        <label className="grow">
          Illustration pour l’écran commun
          <select value={document.imageId ?? ''} onChange={(event) => edit({ imageId: event.target.value || null })}>
            <option value="">Aucune</option>
            {byName(images).map((media) => (
              <option key={media.id} value={media.id}>
                {media.path ? media.name : `${media.name} (fichier absent)`}
              </option>
            ))}
          </select>
        </label>
        <label className="grow">
          Carte pour l’écran commun
          <select value={document.mapId ?? ''} onChange={(event) => edit({ mapId: event.target.value || null })}>
            <option value="">Aucune</option>
            {byName(maps.documents).map((map) => (
              <option key={map.id} value={map.id}>
                {map.name}
              </option>
            ))}
          </select>
        </label>
      </div>
      {document.ambianceId && ambiances.documents.some((ambiance) => ambiance.id === document.ambianceId) && (
        <Link className="text-link start" href={`${root}/ambiances?ambiance=${document.ambianceId}`}>
          Régler cette ambiance
        </Link>
      )}
      {document.mapId && maps.documents.some((map) => map.id === document.mapId) && (
        <Link className="text-link start" href={`${root}/cartes?carte=${document.mapId}`}>
          Préparer cette carte
        </Link>
      )}
      {image?.path && <img className="picture" src={thumbnailAddress(image.id)} alt={image.name} />}

      <button className="danger start" onClick={remove}>
        Supprimer la scène
      </button>
      {failed && <p role="alert">Le serveur ne répond pas. La scène est toujours là.</p>}
    </section>
  );
}
