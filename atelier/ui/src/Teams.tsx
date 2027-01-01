import { Link } from 'wouter';
import { locale, t } from './i18n';
import { useSystems } from './useSystems';
import { useTeams } from './useTeams';

const day = new Intl.DateTimeFormat(locale, { dateStyle: 'long' });

/** The teams that the tables have sent. */
export function Teams() {
  const { loading, value } = useTeams();
  const { nameOf } = useSystems();
  return (
    <section className="exchange">
      <h2>{t`Équipes`}</h2>
      {loading === 'failed' && !value && <p role="alert">{t`Le serveur ne répond pas.`}</p>}
      {value?.length === 0 && (
        <p>{t`Les équipes arrivent toutes seules de la table après chaque partie, avec leurs personnages et leur journal. Il suffit que la table connaisse l’adresse de l’atelier.`}</p>
      )}
      <ul className="cards">
        {value?.map((team) => (
          <li key={team.id}>
            <Link href={`/teams/${team.id}`} className="card">
              <strong>{team.name}</strong>
              <span className="quiet">
                {[nameOf(team.game), team.characters.join(', '), t`à jour du ${day.format(new Date(team.updatedAt))}`].filter(Boolean).join(' · ')}
              </span>
            </Link>
          </li>
        ))}
      </ul>
    </section>
  );
}
