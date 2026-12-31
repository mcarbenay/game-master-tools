import { useState, type FormEvent } from 'react';
import { Link, useLocation } from 'wouter';
import type { Campaign, GameSystem } from './api';
import { Brand } from './Brand';
import { useStore, type DocumentStore } from './documentStore';
import { SaveStatusLine, UndoRemoval, useAttempt } from './feedback';
import { ImportCampaign } from './ImportCampaign';
import { GAMES } from './labels';

const lastChange = new Intl.DateTimeFormat('fr', { day: 'numeric', month: 'long', year: 'numeric' });

export function HomePage({ campaigns }: { campaigns: DocumentStore<Campaign> }) {
  const { loading, entries } = useStore(campaigns);
  const [, navigate] = useLocation();
  const [name, setName] = useState('');
  const [game, setGame] = useState<GameSystem>('ars-magica');
  const [failed, attempt] = useAttempt();

  const create = (event: FormEvent) => {
    event.preventDefault();
    if (!name.trim()) return;
    attempt(async () => {
      const campaign = await campaigns.create({ name, game });
      navigate(`/campagnes/${campaign.id}/univers`);
    });
  };

  const sorted = entries.map((entry) => entry.document).sort((a, b) => b.updatedAt.localeCompare(a.updatedAt));

  return (
    <>
      <header className="top">
        <Brand />
        <SaveStatusLine entries={entries} />
      </header>
      <main className="home">
        <h1>Campagnes</h1>
        {loading === 'waiting' && <p>Chargement…</p>}
        {loading === 'failed' && (
          <p role="alert">
            Le serveur ne répond pas. <button onClick={() => void campaigns.refresh()}>Réessayer</button>
          </p>
        )}
        {loading === 'ready' && sorted.length === 0 && <p>Aucune campagne. Crée la première ci-dessous.</p>}
        <ul className="cards">
          {sorted.map((campaign) => (
            <li key={campaign.id}>
              <Link href={`/campagnes/${campaign.id}/univers`} className="card">
                <strong>{campaign.name}</strong>
                <span className="quiet">
                  {GAMES[campaign.game]}, créée ou modifiée le {lastChange.format(new Date(campaign.updatedAt))}
                </span>
              </Link>
            </li>
          ))}
        </ul>
        <form onSubmit={create} className="new-campaign">
          <h2>Nouvelle campagne</h2>
          <label>
            Nom
            <input value={name} onChange={(event) => setName(event.target.value)} maxLength={200} required />
          </label>
          <label>
            Jeu
            <select value={game} onChange={(event) => setGame(event.target.value as GameSystem)}>
              {Object.entries(GAMES).map(([id, label]) => (
                <option key={id} value={id}>
                  {label}
                </option>
              ))}
            </select>
          </label>
          <button type="submit" className="primary">
            Créer
          </button>
          {failed && <p role="alert">Le serveur ne répond pas. Rien n’a été créé.</p>}
        </form>
        <ImportCampaign />
        <div className="toasts">
          <UndoRemoval store={campaigns} />
        </div>
      </main>
    </>
  );
}
