import { useEffect } from 'react';
import { Link, Redirect, useLocation, useSearchParams } from 'wouter';
import type { LoreEntry } from './api';
import { CampaignSettings } from './CampaignSettings';
import { useStore } from './documentStore';
import { SaveStatusLine, UndoRemoval } from './feedback';
import { isLoreType, LORE_TYPES, loreTypes } from './labels';
import { LoreView } from './LoreView';
import { campaigns, loreOf } from './stores';

export function CampaignPage({ id, section }: { id: string; section: string }) {
  const [, navigate] = useLocation();
  const [search] = useSearchParams();
  const store = loreOf(id);
  const campaignList = useStore(campaigns);
  const lore = useStore(store);
  useEffect(() => void store.refresh(), [store]);

  const campaign = campaignList.entries.find((entry) => entry.document.id === id);
  if (campaignList.loading === 'ready' && !campaign) return <Redirect to="/" replace />;

  const requested = search.get('type');
  const type = isLoreType(requested) ? requested : null;
  const entries: LoreEntry[] = lore.entries.map((entry) => entry.document);
  const root = `/campagnes/${id}`;
  const inLore = section !== 'presentation';

  const rail = (href: string, label: string, on: boolean, count?: number) => (
    <Link key={label} href={href} aria-current={on ? 'page' : undefined}>
      <span>{label}</span>
      {count !== undefined && <span className="quiet">{count}</span>}
    </Link>
  );

  return (
    <>
      <header className="top">
        <Link href="/">
          <strong>Atelier de campagnes</strong>
        </Link>
        <SaveStatusLine entries={[...campaignList.entries, ...lore.entries]} />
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
          {rail(`${root}/presentation`, 'Présentation', !inLore)}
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
        </nav>
        {(campaignList.loading === 'failed' || lore.loading === 'failed') && (
          <main className="message" role="alert">
            <p>Le serveur ne répond pas.</p>
            <button
              onClick={() => {
                void campaigns.refresh();
                void store.refresh();
              }}
            >
              Réessayer
            </button>
          </main>
        )}
        {campaign && lore.loading === 'ready' && (
          inLore ? (
            <LoreView key={type} root={root} store={store} type={type} />
          ) : (
            <CampaignSettings key={campaign.epoch} campaign={campaign} lore={entries} root={root} />
          )
        )}
      </div>
      <UndoRemoval store={store} />
    </>
  );
}
