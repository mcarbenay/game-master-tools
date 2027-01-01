import { useState } from 'react';
import type { Send } from '../ambiance/useRemote';
import { GaugeTile } from '../characters/GaugeTile';
import { SheetEditor } from '../characters/SheetEditor';
import type { CharactersState, SystemPack } from '../characters/types';
import { t } from '../i18n';

interface Props {
  characters: CharactersState;
  system: SystemPack | null;
  send: Send;
}

/** The state of each character, and their sheets when needed. */
export function CharactersZone({ characters, system, send }: Props) {
  const [openId, setOpenId] = useState<string | null>(null);
  const { sheets } = characters;

  return (
    <section className="zone-body" aria-labelledby="zone-title">
      <h2 id="zone-title">{t`Personnages`}</h2>
      {!characters.system && <NoSystem />}
      {characters.system && sheets.length === 0 && (
        <p>{t`Aucun joueur à table. Montre-leur le QR code depuis « Table virtuelle ».`}</p>
      )}
      {system &&
        sheets.map((sheet) => {
          const { personId, player, name } = sheet;
          const unfolded = personId === openId;
          const actions = {
            rename: (next: string) => void send('RenameCharacter', personId, next),
            setTrait: (id: string, value: number) => void send('SetTrait', personId, id, value),
            setGauge: (id: string, state: object) => void send('SetGauge', personId, id, state),
          };
          return (
            <article key={personId} className="card">
              <div className="zone-head">
                <h3>{name || player}</h3>
                {name && <span className="vg-quiet">{player}</span>}
                <button
                  type="button"
                  className="vg-button"
                  aria-expanded={unfolded}
                  aria-label={unfolded ? t`Fermer la fiche de ${name || player}` : t`Ouvrir la fiche de ${name || player}`}
                  onClick={() => setOpenId(unfolded ? null : personId)}
                >
                  {unfolded ? t`Fermer` : t`Fiche`}
                </button>
              </div>
              <div className="gauges">
                {system.gauges.map((gauge) => (
                  <GaugeTile
                    key={gauge.id}
                    gauge={gauge}
                    state={sheet.gauges[gauge.id]}
                    onChange={(state) => actions.setGauge(gauge.id, state)}
                  />
                ))}
              </div>
              {unfolded && <SheetEditor system={system} sheet={sheet} actions={actions} />}
            </article>
          );
        })}
    </section>
  );
}

export const NoSystem = () => (
  <p className="vg-quiet">
    {t`Cette partie n'a pas de système de jeu. Il se choisit dans l'atelier, à la page « Présentation » de la campagne, puis s'installe avec elle.`}
  </p>
);
