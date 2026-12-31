import type { Person } from '../people/types';

/** Zones drawn as planned, with every control disabled until its feature exists. */

const soon = <p className="vg-quiet">À venir. Tout ce qui est grisé ne fonctionne pas encore.</p>;

export function UniverseZone() {
  return (
    <section className="zone-body" aria-labelledby="zone-title">
      <div className="zone-head">
        <h2 id="zone-title">Univers et PNJ</h2>
        <input
          type="search"
          className="vg-input"
          aria-label="Chercher un nom ou un mot"
          placeholder="Chercher un nom ou un mot"
          disabled
        />
      </div>
      {soon}
      <fieldset className="zone-columns" disabled>
        <div className="stack">
          {['Dans cette scène', 'Session', 'Univers'].map((group) => (
            <div key={group} className="stack-tight">
              <h3 className="label">{group}</h3>
              <button type="button" className="vg-item">
                <strong>Fiche</strong>
                <span className="vg-quiet">Venue de l'atelier</span>
              </button>
            </div>
          ))}
          <div className="input-row">
            <input className="vg-input" aria-label="Nom du PNJ improvisé" placeholder="PNJ improvisé : son nom" />
            <button type="button" className="vg-button">
              Ajouter
            </button>
          </div>
        </div>
        <div className="card">
          <h3>Fiche choisie</h3>
          <p className="vg-quiet">Comment le jouer</p>
          <p className="vg-quiet">Ce que les joueurs savent</p>
          <div className="stack-tight">
            <span className="vg-quiet">Lancer en secret</span>
            <div className="vg-group">
              <button type="button" className="vg-button">
                Jet utile
              </button>
            </div>
          </div>
          <div className="stack-tight">
            <span className="vg-quiet">Envers les joueurs</span>
            <div className="vg-group">
              {['Hostile', 'Méfiant', 'Neutre', 'Amical'].map((mood) => (
                <button key={mood} type="button" className="vg-button">
                  {mood}
                </button>
              ))}
            </div>
          </div>
          <label className="vg-field">
            Notes de la partie
            <textarea className="vg-input" rows={2} placeholder="Ce qui s'est dit, ce qui a changé" />
          </label>
        </div>
      </fieldset>
    </section>
  );
}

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
