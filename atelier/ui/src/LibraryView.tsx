import { useCallback, useEffect, useRef, useState } from 'react';
import { library, type LibraryStatus, type Media, type MediaKind } from './api';
import { useStore } from './documentStore';
import { useAttempt } from './feedback';
import { KindFilter } from './KindFilter';
import { MediaSheet } from './MediaSheet';
import { MediaTable } from './MediaTable';
import { medias } from './stores';
import { UploadZone } from './UploadZone';
import type { CampaignMedias } from './useCampaignMedias';
import { locale, plural, t } from './i18n';

const TYPING_DELAY = 250;
const STATUS_DELAY = 1500;

export function LibraryView({ campaign }: { campaign: CampaignMedias }) {
  const { entries } = useStore(medias);
  const [query, setQuery] = useState('');
  const [kind, setKind] = useState<MediaKind | null>(null);
  const [found, setFound] = useState<{ total: number; ids: string[] } | null>(null);
  const [openedId, setOpenedId] = useState<string | null>(null);
  const [searchFailed, attemptSearch] = useAttempt();
  const [failed, attempt] = useAttempt();
  const latest = useRef(0);

  const search = useCallback(
    (kept: string[] = []) =>
      attemptSearch(async () => {
        const turn = ++latest.current;
        const page = await library.search(query, kind, kept.length);
        // A slow answer must not replace the one of a later search.
        if (turn !== latest.current) return;
        medias.absorb(page.items);
        setFound({ total: page.total, ids: [...new Set([...kept, ...page.items.map((media) => media.id)])] });
      }),
    // attemptSearch only sets a state.
    [query, kind],
  );

  useEffect(() => {
    const timer = setTimeout(search, TYPING_DELAY);
    return () => clearTimeout(timer);
  }, [search]);

  const [status, readFolder] = useLibraryStatus(() => {
    search();
    void campaign.refresh();
  });
  const byId = new Map(entries.map((entry) => [entry.document.id, entry]));
  const shown = (found?.ids ?? []).flatMap((id) => byId.get(id)?.document ?? []);
  const opened = openedId ? byId.get(openedId) : undefined;

  return (
    <main className="columns">
      <section className="wide" aria-label={t`Bibliothèque commune`}>
        <div className="row spread">
          <h1>{t`Bibliothèque commune`}</h1>
          <div className="row">
            <LibraryStatusLine status={status} />
            <button onClick={() => attempt(readFolder)} disabled={status?.state === 'reading'}>
              {t`Relire le dossier`}
            </button>
          </div>
        </div>
        {failed && <p role="alert">{t`Le serveur ne répond pas. Réessaie.`}</p>}
        <UploadZone onStored={() => search()} />
        <input
          type="search"
          value={query}
          onChange={(event) => setQuery(event.target.value)}
          aria-label={t`Chercher dans la bibliothèque`}
          placeholder={t`Chercher un nom, un mot-clé ou un dossier`}
        />
        <KindFilter kind={kind} onChange={setKind} />
        {searchFailed && (
          <p role="alert">
            {t`Le serveur ne répond pas.`}{' '}<button onClick={() => search()}>{t`Réessayer`}</button>
          </p>
        )}
        {found && (
          <p role="status" className="quiet">
            {found.total === 0 ? t`Rien trouvé` : plural(found.total, t`${found.total.toLocaleString(locale)} fichier`, t`${found.total.toLocaleString(locale)} fichiers`)}
          </p>
        )}
        {shown.length > 0 && (
          <MediaTable
            medias={shown}
            openedId={openedId}
            onOpen={setOpenedId}
            lastColumn={{
              title: t`Campagne`,
              cell: (media: Media) =>
                campaign.has(media.id) ? (
                  <span className="quiet">{t`Déjà dans la campagne`}</span>
                ) : (
                  <button onClick={() => attempt(() => campaign.add(media))} aria-label={t`Ajouter ${media.name} à la campagne`}>
                    {t`Ajouter`}
                  </button>
                ),
            }}
          />
        )}
        {found && found.ids.length < found.total && (
          <button className="start" onClick={() => search(found.ids)}>
            {t`Afficher la suite`}
          </button>
        )}
      </section>
      {opened && (
        <MediaSheet key={`${opened.document.id}:${opened.epoch}`} entry={opened} onClose={() => setOpenedId(null)} />
      )}
    </main>
  );
}

/** Follows the reading of the folder, and calls back when it is over. */
function useLibraryStatus(onRead: () => void): [LibraryStatus | null, () => Promise<void>] {
  const [status, setStatus] = useState<LibraryStatus | null>(null);
  const [asked, setAsked] = useState(0);
  const read = useRef(onRead);
  useEffect(() => {
    read.current = onRead;
  });

  useEffect(() => {
    let timer: ReturnType<typeof setTimeout>;
    let stopped = false;
    let wasReading = asked > 0;
    const look = async () => {
      const current = await library.status().catch(() => null);
      if (stopped) return;
      setStatus(current);
      const reading = current?.state === 'reading';
      if (wasReading && !reading) read.current();
      wasReading = reading;
      if (reading || !current) timer = setTimeout(look, STATUS_DELAY);
    };
    timer = setTimeout(look, asked ? 300 : 0);
    return () => {
      stopped = true;
      clearTimeout(timer);
    };
  }, [asked]);

  return [
    status,
    async () => {
      await library.readFolder();
      setAsked((count) => count + 1);
    },
  ];
}

function LibraryStatusLine({ status }: { status: LibraryStatus | null }) {
  if (!status) return null;
  if (status.state === 'reading') {
    return (
      <span role="status" className="quiet">
        {status.total ? t`Lecture du dossier : ${status.done} sur ${status.total}` : t`Lecture du dossier…`}
      </span>
    );
  }
  if (status.state === 'missing') return <span role="alert">{t`Dossier vide ou introuvable. Le NAS est-il allumé ?`}</span>;
  if (status.state === 'failed') return <span role="alert">{t`La lecture du dossier a échoué.`}</span>;
  if (status.unreadable) return <span role="alert">{t`${status.unreadable} éléments illisibles, ignorés`}</span>;
  return null;
}
