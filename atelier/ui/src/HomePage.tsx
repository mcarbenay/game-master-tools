import { useState, type FormEvent } from 'react';
import { Link, useLocation } from 'wouter';
import type { Campaign, GameSystem } from './api';
import { Brand } from './Brand';
import { useStore, type DocumentStore } from './documentStore';
import { SaveStatusLine, UndoRemoval, useAttempt } from './feedback';
import { ImportCampaign } from './ImportCampaign';
import { GAMES } from './labels';
import { LanguageChoice } from './LanguageChoice';
import { locale, t } from './i18n';

const lastChange = new Intl.DateTimeFormat(locale, { day: 'numeric', month: 'long', year: 'numeric' });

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
      navigate(`/campaigns/${campaign.id}/lore`);
    });
  };

  const sorted = entries.map((entry) => entry.document).sort((a, b) => b.updatedAt.localeCompare(a.updatedAt));

  return (
    <>
      <header className="top">
        <Brand />
        <div className="top-end">
          <SaveStatusLine entries={entries} />
          <LanguageChoice />
        </div>
      </header>
      <main className="home">
        <h1>{t`Campagnes`}</h1>
        {loading === 'waiting' && <p>{t`Chargement…`}</p>}
        {loading === 'failed' && (
          <p role="alert">
            {t`Le serveur ne répond pas.`}{' '}<button onClick={() => void campaigns.refresh()}>{t`Réessayer`}</button>
          </p>
        )}
        {loading === 'ready' && sorted.length === 0 && <p>{t`Aucune campagne. Crée la première ci-dessous.`}</p>}
        <ul className="cards">
          {sorted.map((campaign) => (
            <li key={campaign.id}>
              <Link href={`/campaigns/${campaign.id}/lore`} className="card">
                <strong>{campaign.name}</strong>
                <span className="quiet">
                  {t`${GAMES[campaign.game]}, créée ou modifiée le ${lastChange.format(new Date(campaign.updatedAt))}`}
                </span>
              </Link>
            </li>
          ))}
        </ul>
        <form onSubmit={create} className="new-campaign">
          <h2>{t`Nouvelle campagne`}</h2>
          <label>
            {t`Nom`}
            <input value={name} onChange={(event) => setName(event.target.value)} maxLength={200} required />
          </label>
          <label>
            {t`Jeu`}
            <select value={game} onChange={(event) => setGame(event.target.value as GameSystem)}>
              {Object.entries(GAMES).map(([id, label]) => (
                <option key={id} value={id}>
                  {label}
                </option>
              ))}
            </select>
          </label>
          <button type="submit" className="primary">
            {t`Créer`}
          </button>
          {failed && <p role="alert">{t`Le serveur ne répond pas. Rien n’a été créé.`}</p>}
        </form>
        <ImportCampaign />
        <div className="toasts">
          <UndoRemoval store={campaigns} />
        </div>
      </main>
    </>
  );
}
