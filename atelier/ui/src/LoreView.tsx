import { useEffect, useRef, useState } from 'react';
import { Link, useLocation, useSearchParams } from 'wouter';
import type { LoreEntry, LoreType, Scene } from './api';
import { useStore, type DocumentStore, type Entry } from './documentStore';
import { EntryImages } from './EntryImages';
import { SaveProblem, useAttempt } from './feedback';
import { LORE_SLUGS, LORE_TYPES, loreTypes } from './labels';
import { loreIdsOf } from './scenario';
import { SceneLinks } from './SceneLinks';
import { TextEditor } from './TextEditor';
import type { CampaignMedias } from './useCampaignMedias';
import { mentionedIds, plain, searchable } from './text';
import { locale, t } from './i18n';

interface Props {
  root: string;
  store: DocumentStore<LoreEntry>;
  scenes: Scene[];
  medias: CampaignMedias;
  /** Null shows every type. */
  type: LoreType | null;
}

const byName = new Intl.Collator(locale, { sensitivity: 'base', numeric: true });

export function LoreView({ root, store, scenes, medias, type }: Props) {
  const { entries } = useStore(store);
  const [search] = useSearchParams();
  const [, navigate] = useLocation();
  const [query, setQuery] = useState('');
  const [justCreated, setJustCreated] = useState('');
  const [failed, attempt] = useAttempt();

  const addressOf = (id: string) => `${root}/lore?${new URLSearchParams({ ...(type && { type: LORE_SLUGS[type] }), entry: id })}`;
  const inType = entries
    .filter(({ document }) => !type || document.type === type)
    .sort((a, b) => byName.compare(a.document.name, b.document.name));
  const words = plain(query).split(/\s+/).filter(Boolean);
  const visible = inType.filter(({ document }) => {
    const content = `${plain(document.name)} ${searchable(document.text)} ${plain(document.acting)} ${plain(document.rolls)}`;
    return words.every((word) => content.includes(word));
  });

  const opened = entries.find((entry) => entry.document.id === search.get('entry'));
  const first = inType[0]?.document.id;
  // The address always names the open entry: renaming it may move it in the list.
  useEffect(() => {
    if (!opened && first) navigate(addressOf(first), { replace: true });
  });

  const create = () =>
    attempt(async () => {
      const entry = await store.create({ type: type ?? 'lieu', name: t`Nouvelle fiche` });
      setQuery('');
      setJustCreated(entry.id);
      navigate(addressOf(entry.id));
    });

  return (
    <main className="columns">
      <section className="list" aria-label={t`Fiches`}>
        <div className="row spread">
          <h1>{type ? LORE_TYPES[type].many : t`Toutes les fiches`}</h1>
          <button onClick={create}>{t`Nouvelle fiche`}</button>
        </div>
        {failed && <p role="alert">{t`Le serveur ne répond pas. Réessaie.`}</p>}
        <input
          type="search"
          value={query}
          onChange={(event) => setQuery(event.target.value)}
          aria-label={t`Chercher dans les fiches`}
          placeholder={t`Chercher`}
        />
        {inType.length === 0 && <p className="quiet">{t`Aucune fiche pour l’instant.`}</p>}
        {inType.length > 0 && visible.length === 0 && <p className="quiet">{t`Rien trouvé. Essaie un autre mot.`}</p>}
        <ul>
          {visible.map(({ document }) => (
            <li key={document.id}>
              <Link href={addressOf(document.id)} aria-current={document === opened?.document ? 'true' : undefined}>
                <strong>{document.name.trim() || t`Sans nom`}</strong>
                <span className="quiet">
                  {LORE_TYPES[document.type].one}
                  {document.knownToPlayers && t`, connu des joueurs`}
                </span>
              </Link>
            </li>
          ))}
        </ul>
      </section>
      {opened && (
        <EntrySheet
          key={`${opened.document.id}:${opened.epoch}`}
          entry={opened}
          all={entries.map((entry) => entry.document)}
          store={store}
          isNew={opened.document.id === justCreated}
          scenes={scenes.filter((scene) => loreIdsOf(scene).has(opened.document.id))}
          medias={medias}
          root={root}
        />
      )}
    </main>
  );
}

interface SheetProps {
  entry: Entry<LoreEntry>;
  all: LoreEntry[];
  store: DocumentStore<LoreEntry>;
  isNew: boolean;
  /** The scenes that use this entry. */
  scenes: Scene[];
  medias: CampaignMedias;
  root: string;
}

function EntrySheet({ entry, all, store, isNew, scenes, medias, root }: SheetProps) {
  const addressOf = (id: string) => `${root}/lore?entry=${id}`;
  const { document } = entry;
  const [, navigate] = useLocation();
  const [failed, attempt] = useAttempt();
  const nameField = useRef<HTMLInputElement>(null);
  const edit = (changes: Partial<LoreEntry>) => store.edit(document.id, changes);
  const citedIn = all.filter((other) => other.id !== document.id && mentionedIds(other.text).has(document.id));

  useEffect(() => {
    if (isNew) nameField.current?.select();
  }, [isNew]);

  return (
    <section className="sheet" aria-label={t`Fiche ouverte`}>
      <SaveProblem store={store} entry={entry} />
      <div className="row">
        <label className="grow">
          {t`Nom`}
          <input
            ref={nameField}
            value={document.name}
            maxLength={200}
            onChange={(event) => edit({ name: event.target.value })}
          />
        </label>
        <label>
          {t`Type`}
          <select value={document.type} onChange={(event) => edit({ type: event.target.value as LoreType })}>
            {loreTypes.map((type) => (
              <option key={type} value={type}>
                {LORE_TYPES[type].one}
              </option>
            ))}
          </select>
        </label>
      </div>
      <TextEditor
        label={t`Texte`}
        initialText={document.text}
        lore={all}
        onChange={(text) => edit({ text })}
        onOpen={(id) => navigate(addressOf(id))}
      />
      {(document.type === 'pnj' || document.type === 'lieu' || document.imageIds.length > 0) && (
        <EntryImages entry={document} store={store} medias={medias} />
      )}
      {document.type === 'pnj' && (
        <>
          <label>
            {t`Comment le jouer`}
            <textarea
              rows={2}
              value={document.acting}
              placeholder={t`Voix, gestes, manies`}
              onChange={(event) => edit({ acting: event.target.value })}
            />
          </label>
          <label>
            {t`Jets utiles, un par ligne`}
            <textarea
              rows={3}
              value={document.rolls}
              placeholder={t`Baratin +3`}
              onChange={(event) => edit({ rolls: event.target.value })}
            />
          </label>
        </>
      )}
      <label className="check">
        <input
          type="checkbox"
          checked={document.knownToPlayers}
          onChange={(event) => edit({ knownToPlayers: event.target.checked })}
        />
        {t`Connu des joueurs. Ils voient le nom, jamais ces textes.`}
      </label>
      <div className="cited">
        <h2>{t`Citée dans`}</h2>
        {citedIn.length === 0 && <span className="quiet">{t`Aucune autre fiche`}</span>}
        {citedIn.map((other) => (
          <Link key={other.id} href={addressOf(other.id)}>
            {other.name}
          </Link>
        ))}
      </div>
      <SceneLinks scenes={scenes} root={root} />
      <button className="danger start" onClick={() => attempt(() => store.remove(document.id))}>
        {t`Supprimer la fiche`}
      </button>
      {failed && <p role="alert">{t`Le serveur ne répond pas. La fiche est toujours là.`}</p>}
    </section>
  );
}
