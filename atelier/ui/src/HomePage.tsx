import { useState } from 'react';
import { Link } from 'wouter';
import type { Campaign } from './api';
import { useStore } from './documentStore';
import { SaveStatusLine, UndoRemoval } from './feedback';
import { ImportCampaign } from './ImportCampaign';
import { NewCampaign } from './NewCampaign';
import { campaigns } from './stores';
import type { TeamSummary } from './teams';
import { excerpt } from './text';
import { TopBar } from './TopBar';
import { useSystems } from './useSystems';
import { useTeams } from './useTeams';
import { locale, t } from './i18n';

const lastChange = new Intl.DateTimeFormat(locale, { day: 'numeric', month: 'long', year: 'numeric' });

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
        <ul className="cards">
          {sorted.map((campaign) => (
            <li key={campaign.id}>
              <CampaignCard campaign={campaign} teams={teams.filter((team) => team.campaigns.includes(campaign.id))} />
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

function CampaignCard({ campaign, teams }: { campaign: Campaign; teams: TeamSummary[] }) {
  const { nameOf } = useSystems();
  const about = excerpt(campaign.text);
  return (
    <Link href={`/campaigns/${campaign.id}/lore`} className="card">
      <span className="card-kind">{nameOf(campaign.game)}</span>
      <strong>{campaign.name}</strong>
      {about && <span className="card-text">{about}</span>}
      <span className="card-foot quiet">
        {teams.length > 0 && <span>{t`Jouée par ${teams.map((team) => team.name).join(', ')}`}</span>}
        <span>{t`Modifiée le ${lastChange.format(new Date(campaign.updatedAt))}`}</span>
      </span>
    </Link>
  );
}
