import type { Remote } from '../ambiance/useRemote';
import { CampaignCard } from './CampaignCard';
import { InstallPanel } from './InstallPanel';
import type { TableStatus } from './types';

interface Props {
  table: TableStatus;
  remote: Remote;
  updateReady: boolean;
  onSettings: () => void;
}

/** What every screen shows while nothing is being played. */
export function HomeScreen({ table, remote, updateReady, onSettings }: Props) {
  const { send, connected, error } = remote;

  return (
    <div className="home vg">
      <header className="vg-tablebar">
        <img className="vg-emblem" src="/embleme.svg" alt="" />
        <span className="vg-name">Viginti</span>
        <button type="button" className="vg-button" onClick={onSettings}>
          {updateReady ? 'Réglages : mise à jour disponible' : 'Réglages'}
        </button>
      </header>
      <main>
        <h1>À quoi joue-t-on ?</h1>
        {(!connected || error) && (
          <div className="vg-notice" role="alert">
            <p>{error ?? 'Connexion perdue. Nouvelle tentative en cours…'}</p>
          </div>
        )}

        <section aria-labelledby="role-playing">
          <h2 id="role-playing">Jeu de rôle</h2>
          <div className="campaigns">
            {table.campaigns.map((campaign) => (
              <CampaignCard key={campaign.id} campaign={campaign} send={send} />
            ))}
            {table.campaigns.length === 0 && (
              <p className="vg-quiet">Aucune campagne sur la table. Installes-en une pour commencer.</p>
            )}
            <div className="campaign">
              <h3>Sans campagne</h3>
              <p className="vg-quiet">Les sons et les scènes rangés sur la table.</p>
              <div className="campaign-actions">
                <button type="button" className="vg-button" onClick={() => void send('Launch', null, null)}>
                  Lancer l'ambiance seule
                </button>
              </div>
            </div>
          </div>
        </section>

        <div className="home-games">
          <InstallPanel table={table} send={send} />
          <section aria-labelledby="later">
            <h2 id="later">Autres jeux</h2>
            <div className="home-later">
              {['Jeux de société', 'Jeux de plateau'].map((name) => (
                <button key={name} type="button" className="vg-button" disabled>
                  {name} : plus tard
                </button>
              ))}
            </div>
          </section>
        </div>
      </main>
    </div>
  );
}
