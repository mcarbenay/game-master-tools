import type { Person } from '../people/types';

/** Zones drawn as planned, with every control disabled until its feature exists. */

const soon = <p className="vg-quiet">À venir. Tout ce qui est grisé ne fonctionne pas encore.</p>;

export function CharactersZone({ players }: { players: Person[] }) {
  return (
    <section className="zone-body" aria-labelledby="zone-title">
      <h2 id="zone-title">Personnages</h2>
      {soon}
      {players.length === 0 && <p>Aucun joueur à table. Montre-leur le QR code depuis « Table virtuelle ».</p>}
      {players.map((player) => (
        <div key={player.id} className="card">
          <div className="zone-head">
            <h3>{player.name}</h3>
            <span className="vg-quiet">Pas encore de fiche</span>
          </div>
          <fieldset className="character-gauges" disabled>
            {['Points', 'Blessures', 'Fatigue'].map((gauge) => (
              <div key={gauge} className="gauge-line">
                <span>{gauge}</span>
                <Steps label={gauge} />
              </div>
            ))}
          </fieldset>
        </div>
      ))}
    </section>
  );
}

export function ActionsZone({ players }: { players: Person[] }) {
  return (
    <section className="zone-body" aria-labelledby="zone-title">
      <h2 id="zone-title">Actions</h2>
      {soon}
      <fieldset className="zone-columns" disabled>
        <div className="stack">
          <h3>Demander un jet</h3>
          <select className="vg-input" aria-label="Jet demandé">
            <option>Choisir un jet</option>
          </select>
          <div className="gauge-line">
            <span>
              Difficulté <span className="vg-quiet">(invisible)</span>
            </span>
            <Steps label="Difficulté" />
          </div>
          <div className="vg-group">
            {players.map((player) => (
              <button key={player.id} type="button" className="vg-button">
                {player.name}
              </button>
            ))}
          </div>
          <button type="button" className="vg-button is-primary main-action">
            Demander
          </button>
          <h3>Jet du MJ</h3>
          <div className="gauge-line">
            <span>Bonus</span>
            <Steps label="Bonus" />
            <button type="button" className="vg-button">
              Jet secret
            </button>
          </div>
        </div>
        <div className="stack">
          <h3>Journal</h3>
          <p className="vg-quiet">Les jets de la table arriveront ici, y compris les jets secrets.</p>
          <h3>Compteurs de la table</h3>
          <div className="input-row">
            <input className="vg-input" aria-label="Nom du nouveau compteur" placeholder="Nouveau compteur" />
            <button type="button" className="vg-button">
              Ajouter
            </button>
          </div>
        </div>
      </fieldset>
    </section>
  );
}

function Steps({ label }: { label: string }) {
  return (
    <span className="steps">
      <button type="button" className="vg-button is-icon" aria-label={`${label}, moins`}>
        −
      </button>
      <strong>0</strong>
      <button type="button" className="vg-button is-icon" aria-label={`${label}, plus`}>
        +
      </button>
    </span>
  );
}
