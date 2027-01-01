import { useEffect, useState } from 'react';
import { Link } from 'wouter';
import type { Campaign } from './api';
import { Cover } from './Cover';
import { useStore } from './documentStore';
import { SaveStatusLine, UndoRemoval } from './feedback';
import { ImportCampaign } from './ImportCampaign';
import { NewCampaign } from './NewCampaign';
import { inOrder } from './scenario';
import { campaigns, sessionsOf } from './stores';
import type { TeamSummary } from './teams';
import { TopBar } from './TopBar';
import { useTeams } from './useTeams';
import { locale, plural, t } from './i18n';

const dayAndMonth = new Intl.DateTimeFormat(locale, { day: 'numeric', month: 'long' });

export function HomePage() {
  const { loading, entries } = useStore(campaigns);
  const teams = useTeams().value ?? [];
  const [creating, setCreating] = useState(false);

  const sorted = entries.map((entry) => entry.document).sort((a, b) => b.updatedAt.localeCompare(a.updatedAt));
  const empty = loading === 'ready' && sorted.length === 0;

  return (
    <>
      <TopBar place="campaigns">
        <SaveStatusLine entries={entries} />
      </TopBar>
      <main className="home">
        <div className="page-head">
          <h1>{t`Campagnes`}</h1>
          <ImportCampaign />
          {!empty && (
            <button className="primary" aria-expanded={creating} onClick={() => setCreating(!creating)}>
              {t`Nouvelle campagne`}
            </button>
          )}
        </div>
        {empty && <p>{t`Aucune campagne. Crée la première ci-dessous.`}</p>}
        {(creating || empty) && <NewCampaign onCancel={empty ? undefined : () => setCreating(false)} />}
        {loading === 'waiting' && <p>{t`Chargement…`}</p>}
        {loading === 'failed' && (
          <p role="alert">
            {t`Le serveur ne répond pas.`}{' '}<button onClick={() => void campaigns.refresh()}>{t`Réessayer`}</button>
          </p>
        )}
        <ul className="shelf">
          {sorted.map((campaign) => (
            <li key={campaign.id}>
              <Book campaign={campaign} teams={teams.filter((team) => team.campaigns.includes(campaign.id))} />
            </li>
          ))}
        </ul>
        <div className="toasts">
          <UndoRemoval store={campaigns} />
        </div>
      </main>
    </>
  );
}

/** A book on the shelf, with what comes next written under it. */
function Book({ campaign, teams }: { campaign: Campaign; teams: TeamSummary[] }) {
  const store = sessionsOf(campaign.id);
  const { loading, entries } = useStore(store);
  useEffect(() => void store.refresh(), [store]);

  const sessions = inOrder(entries.map((entry) => entry.document));
  const today = new Date().toLocaleDateString('sv'); // As 2027-01-09, in the local time.
  const next = sessions.filter((session) => session.date && session.date >= today).sort((a, b) => a.date!.localeCompare(b.date!))[0];
  const state = next
    ? t`Session ${sessions.indexOf(next) + 1} le ${dayAndMonth.format(new Date(`${next.date}T12:00`))}`
    : sessions.length === 0
      ? t`Pas encore de session`
      : plural(sessions.length, t`${sessions.length} session`, t`${sessions.length} sessions`);

  return (
    <Link href={`/campaigns/${campaign.id}/lore`}>
      <Cover campaign={campaign} />
      <span className="caption">
        {loading === 'ready' && <strong>{state}</strong>}
        <span className="quiet">
          {teams.length > 0 ? t`jouée par ${teams.map((team) => team.name).join(', ')}` : t`pas encore jouée`}
        </span>
      </span>
    </Link>
  );
}
