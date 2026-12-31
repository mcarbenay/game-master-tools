import type { Person } from '../people/types';
import { t } from '../i18n';

/** Zones drawn as planned, with every control disabled until its feature exists. */

const soon = <p className="vg-quiet">{t`À venir. Tout ce qui est grisé ne fonctionne pas encore.`}</p>;

export function CharactersZone({ players }: { players: Person[] }) {
  return (
    <section className="zone-body" aria-labelledby="zone-title">
      <h2 id="zone-title">{t`Personnages`}</h2>
      {soon}
      {players.length === 0 && <p>{t`Aucun joueur à table. Montre-leur le QR code depuis « Table virtuelle ».`}</p>}
      {players.map((player) => (
        <div key={player.id} className="card">
          <div className="zone-head">
            <h3>{player.name}</h3>
            <span className="vg-quiet">{t`Pas encore de fiche`}</span>
          </div>
          <fieldset className="character-gauges" disabled>
            {[t`Points`, t`Blessures`, t`Fatigue`].map((gauge) => (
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
      <h2 id="zone-title">{t`Actions`}</h2>
      {soon}
      <fieldset className="zone-columns" disabled>
        <div className="stack">
          <h3>{t`Demander un jet`}</h3>
          <select className="vg-input" aria-label={t`Jet demandé`}>
            <option>{t`Choisir un jet`}</option>
          </select>
          <div className="gauge-line">
            <span>
              {t`Difficulté`}{' '}<span className="vg-quiet">{t`(invisible)`}</span>
            </span>
            <Steps label={t`Difficulté`} />
          </div>
          <div className="vg-group">
            {players.map((player) => (
              <button key={player.id} type="button" className="vg-button">
                {player.name}
              </button>
            ))}
          </div>
          <button type="button" className="vg-button is-primary main-action">
            {t`Demander`}
          </button>
          <h3>{t`Jet du MJ`}</h3>
          <div className="gauge-line">
            <span>{t`Bonus`}</span>
            <Steps label={t`Bonus`} />
            <button type="button" className="vg-button">
              {t`Jet secret`}
            </button>
          </div>
        </div>
        <div className="stack">
          <h3>{t`Journal`}</h3>
          <p className="vg-quiet">{t`Les jets de la table arriveront ici, y compris les jets secrets.`}</p>
          <h3>{t`Compteurs de la table`}</h3>
          <div className="input-row">
            <input className="vg-input" aria-label={t`Nom du nouveau compteur`} placeholder={t`Nouveau compteur`} />
            <button type="button" className="vg-button">
              {t`Ajouter`}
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
