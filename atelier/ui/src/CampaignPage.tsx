import type { ReactNode } from 'react';
import { Link, Redirect, useLocation, useSearchParams } from 'wouter';
import type { Versioned } from './api';
import { AmbianceView } from './AmbianceView';
import { Brand } from './Brand';
import { CampaignMediaView } from './CampaignMediaView';
import { CampaignSettings } from './CampaignSettings';
import { useStore, type Entry } from './documentStore';
import { SaveStatusLine, UndoRemoval } from './feedback';
import { GenericStepsView } from './GenericStepsView';
import { isLoreType, LORE_TYPES, loreTypes } from './labels';
import { LibraryView } from './LibraryView';
import { LoreView } from './LoreView';
import { MapView } from './MapView';
import { SessionRail } from './SessionRail';
import { SessionView } from './SessionView';
import { campaigns, medias as mediaStore } from './stores';
import { useCampaignContent } from './useCampaignContent';

export function CampaignPage({ id, section }: { id: string; section: string }) {
  const [, navigate] = useLocation();
  const [search] = useSearchParams();
  const campaignList = useStore(campaigns);
  const seenMedias = useStore(mediaStore);
  const content = useCampaignContent(id);
  const { lore, ambiances, maps, sessions, scenes, medias } = content;

  const campaign = campaignList.entries.find((entry) => entry.document.id === id);
  if (campaignList.loading === 'ready' && !campaign) return <Redirect to="/" replace />;

  const requested = search.get('type');
  const type = isLoreType(requested) ? requested : null;
  const root = `/campagnes/${id}`;
  const inLore = section === 'univers';
  const states = [campaignList.loading, ...content.states];

  const rail = (href: string, label: string, on: boolean, count?: number) => (
    <Link key={label} href={href} aria-current={on ? 'page' : undefined}>
      <span>{label}</span>
      {count !== undefined && <span className="quiet">{count}</span>}
    </Link>
  );

  const views: Record<string, () => ReactNode> = {
    presentation: () =>
      campaign && <CampaignSettings key={campaign.epoch} campaign={campaign} lore={lore.documents} medias={medias} root={root} />,
    univers: () => <LoreView key={type} root={root} store={lore.store} scenes={scenes.documents} type={type} />,
    medias: () => (
      <CampaignMediaView
        root={root}
        medias={medias}
        ambiances={ambiances.documents}
        scenes={scenes.documents}
        maps={maps.documents}
      />
    ),
    ambiances: () => (
      <AmbianceView root={root} store={ambiances.store} medias={medias} scenes={scenes.documents} />
    ),
    cartes: () => <MapView root={root} content={content} />,
    bibliotheque: () => <LibraryView campaign={medias} />,
    session: () => <SessionView root={root} content={content} />,
    etapes: () => <GenericStepsView root={root} content={content} />,
  };
  if (!(section in views)) return <Redirect to={`${root}/univers`} replace />;

  return (
    <>
      <header className="top">
        <Link href="/">
          <Brand />
        </Link>
        <SaveStatusLine
          entries={[campaignList, lore, ambiances, maps, sessions, scenes, seenMedias].flatMap(({ entries }) => entries as Entry<Versioned>[])}
        />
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
          {rail(`${root}/univers`, 'Toutes les fiches', inLore && !type, lore.documents.length)}
          {loreTypes.map((key) =>
            rail(
              `${root}/univers?type=${key}`,
              LORE_TYPES[key].many,
              inLore && type === key,
              lore.documents.filter((entry) => entry.type === key).length,
            ),
          )}
          <h2>Médias</h2>
          {rail(`${root}/medias`, 'Images et sons', section === 'medias', medias.entries.length)}
          {rail(`${root}/ambiances`, 'Ambiances', section === 'ambiances', ambiances.documents.length)}
          {rail(`${root}/cartes`, 'Cartes', section === 'cartes', maps.documents.length)}
          {rail(`${root}/bibliotheque`, 'Bibliothèque commune', section === 'bibliotheque')}
          <SessionRail root={root} content={content} openedId={section === 'session' ? search.get('session') : null} />
          {rail(`${root}/etapes`, 'Étapes génériques', section === 'etapes', scenes.documents.filter((scene) => !scene.sessionId).length)}
        </nav>
        {states.includes('failed') && (
          <main className="message" role="alert">
            <p>Le serveur ne répond pas.</p>
            <button
              onClick={() => {
                void campaigns.refresh();
                content.refresh();
              }}
            >
              Réessayer
            </button>
          </main>
        )}
        {states.every((state) => state === 'ready') && views[section]()}
      </div>
      <div className="toasts">
        <UndoRemoval store={lore.store} />
        <UndoRemoval store={ambiances.store} />
        <UndoRemoval store={maps.store} />
        <UndoRemoval store={sessions.store} />
        <UndoRemoval store={scenes.store} />
      </div>
    </>
  );
}
