import { Link } from 'wouter';
import { useStore } from './documentStore';
import { campaigns } from './stores';
import { TopBar } from './TopBar';
import { useSystems } from './useSystems';
import { useTeams } from './useTeams';
import { locale, t } from './i18n';

const day = new Intl.DateTimeFormat(locale, { dateStyle: 'long' });

/** The teams that the tables have sent. */
export function TeamsPage() {
  const { loading, value } = useTeams();
  const { nameOf } = useSystems();
  const known = useStore(campaigns).entries.map((entry) => entry.document);
  return (
    <>
      <TopBar place="teams" />
      <main className="home">
        <div className="page-head">
          <h1>{t`Équipes`}</h1>
        </div>
        {loading === 'waiting' && <p>{t`Chargement…`}</p>}
        {loading === 'failed' && !value && <p role="alert">{t`Le serveur ne répond pas.`}</p>}
        {value?.length === 0 && (
          <div className="panel">
            <h2>{t`Aucune équipe pour l’instant`}</h2>
            <p>{t`Les équipes arrivent toutes seules de la table après chaque partie, avec leurs personnages et leur journal. Il suffit que la table connaisse l’adresse de l’atelier.`}</p>
          </div>
        )}
        <ul className="contents">
          {value?.map((team) => {
            const played = known.filter((campaign) => team.campaigns.includes(campaign.id)).map((campaign) => campaign.name);
            return (
              <li key={team.id}>
                <Link href={`/teams/${team.id}`}>
                  <strong>{team.name}</strong>
                  <span>{nameOf(team.game)}</span>
                  <span>
                    {team.characters.join(', ') || t`Aucun personnage.`}
                    <span className="quiet">
                      {played.length > 0 && t`A joué à ${played.join(', ')}`}
                    </span>
                    <span className="quiet">
                      {t`À jour du ${day.format(new Date(team.updatedAt))}`}
                    </span>
                  </span>
                </Link>
              </li>
            );
          })}
        </ul>
      </main>
    </>
  );
}
