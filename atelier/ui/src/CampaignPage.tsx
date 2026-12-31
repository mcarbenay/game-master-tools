import { useEffect, type ReactNode } from 'react';
import { Link, Redirect, useLocation, useSearchParams } from 'wouter';
import { AmbianceView } from './AmbianceView';
import { CampaignMediaView } from './CampaignMediaView';
import { CampaignSettings } from './CampaignSettings';
import { useStore } from './documentStore';
import { SaveStatusLine, UndoRemoval } from './feedback';
import { isLoreType, LORE_TYPES, loreTypes } from './labels';
import { LibraryView } from './LibraryView';
import { LoreView } from './LoreView';
import { ambiancesOf, campaigns, loreOf, medias as mediaStore } from './stores';
import { useCampaignMedias } from './useCampaignMedias';

export function CampaignPage({ id, section }: { id: string; section: string }) {
  const [, navigate] = useLocation();
  const [search] = useSearchParams();
  const loreStore = loreOf(id);
  const ambianceStore = ambiancesOf(id);
  const campaignList = useStore(campaigns);
  const lore = useStore(loreStore);
  const ambiances = useStore(ambianceStore);
  const seenMedias = useStore(mediaStore);
  const medias = useCampaignMedias(id);
  const refresh = () => {
    void loreStore.refresh();
    void ambianceStore.refresh();
  };
  useEffect(refresh, [loreStore, ambianceStore]);

  const campaign = campaignList.entries.find((entry) => entry.document.id === id);
  if (campaignList.loading === 'ready' && !campaign) return <Redirect to="/" replace />;

  const requested = search.get('type');
  const type = isLoreType(requested) ? requested : null;
  const entries = lore.entries.map((entry) => entry.document);
  const ambianceList = ambiances.entries.map((entry) => entry.document);
  const root = `/campagnes/${id}`;
  const inLore = section === 'univers';
  const states = [campaignList.loading, lore.loading, ambiances.loading, medias.loading];

  const rail = (href: string, label: string, on: boolean, count?: number) => (
    <Link key={label} href={href} aria-current={on ? 'page' : undefined}>
      <span>{label}</span>
      {count !== undefined && <span className="quiet">{count}</span>}
    </Link>
  );

  const views: Record<string, () => ReactNode> = {
    presentation: () =>
      campaign && <CampaignSettings key={campaign.epoch} campaign={campaign} lore={entries} root={root} />,
    univers: () => <LoreView key={type} root={root} store={loreStore} type={type} />,
    medias: () => <CampaignMediaView root={root} medias={medias} ambiances={ambianceList} />,
    ambiances: () => <AmbianceView root={root} store={ambianceStore} medias={medias} />,
    bibliotheque: () => <LibraryView campaign={medias} />,
  };
  if (!(section in views)) return <Redirect to={`${root}/univers`} replace />;

  return (
    <>
      <header className="top">
        <Link href="/">
          <strong>Atelier de campagnes</strong>
        </Link>
        <SaveStatusLine entries={[...campaignList.entries, ...lore.entries, ...ambiances.entries, ...seenMedias.entries]} />
      </header>
      <div className="workshop">
        <nav className="rail" aria-label="Contenu de la campagne">
          <label>
            Campagne
            <select value={id} onChange={(event) => navigate(`/campagnes/${event.target.value}/univers`)}>
              {campaignList.entries.map(({ document }) => (
                <option key={document.id} value={document.id}>
                  {document.name}
                </option>
              ))}
            </select>
          </label>
          {rail(`${root}/presentation`, 'Présentation', section === 'presentation')}
          <h2>Univers</h2>
          {rail(`${root}/univers`, 'Toutes les fiches', inLore && !type, entries.length)}
          {loreTypes.map((key) =>
            rail(
              `${root}/univers?type=${key}`,
              LORE_TYPES[key].many,
              inLore && type === key,
              entries.filter((entry) => entry.type === key).length,
            ),
          )}
          <h2>Médias</h2>
          {rail(`${root}/medias`, 'Images et sons', section === 'medias', medias.entries.length)}
          {rail(`${root}/ambiances`, 'Ambiances', section === 'ambiances', ambianceList.length)}
          {rail(`${root}/bibliotheque`, 'Bibliothèque commune', section === 'bibliotheque')}
        </nav>
        {states.includes('failed') && (
          <main className="message" role="alert">
            <p>Le serveur ne répond pas.</p>
            <button
              onClick={() => {
                void campaigns.refresh();
                void medias.refresh();
                refresh();
              }}
            >
              Réessayer
            </button>
          </main>
        )}
        {states.every((state) => state === 'ready') && views[section]()}
      </div>
      <div className="toasts">
        <UndoRemoval store={loreStore} />
        <UndoRemoval store={ambianceStore} />
      </div>
    </>
  );
}
