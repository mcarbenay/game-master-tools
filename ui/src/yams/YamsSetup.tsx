import { useState } from 'react';
import type { Remote } from '../ambiance/useRemote';
import { QrCode } from '../people/QrCode';
import type { RoomState } from '../people/types';
import { t } from '../i18n';

const MAX_PLAYERS = 8;

interface Props {
  room: RoomState;
  remote: Remote;
  onClose: () => void;
}

/** Who plays. Those whose phone is on are already chosen, and others may still arrive. */
export function YamsSetup({ room, remote, onClose }: Props) {
  const { people, send, connected, error } = remote;
  const [choices, setChoices] = useState<Record<string, boolean>>({});
  const plays = (id: string, name: string) => choices[id] ?? room.present.includes(name);
  const chosen = people.filter((person) => plays(person.id, person.name)).map((person) => person.id);

  return (
    <div className="home vg">
      <header className="vg-tablebar">
        <img className="vg-emblem" src="/emblem.svg" alt="" />
        <h1 className="vg-name">{t`Yams`}</h1>
        <button type="button" className="vg-button" onClick={onClose}>
          {t`Revenir à l'accueil`}
        </button>
      </header>
      <main className="settings-page">
        {(!connected || error) && (
          <div className="vg-notice" role="alert">
            <p>{error ?? t`Connexion perdue. Nouvelle tentative en cours…`}</p>
          </div>
        )}
        <section aria-labelledby="players">
          <h2 id="players">{t`Qui joue ?`}</h2>
          <div>
            {people.map(({ id, name }) => (
              <label key={id} className="vg-check">
                <input type="checkbox" checked={plays(id, name)} onChange={(event) => setChoices({ ...choices, [id]: event.target.checked })} />
                <span>
                  {name} {!room.present.includes(name) && <span className="vg-quiet">{t`(pas connecté)`}</span>}
                </span>
              </label>
            ))}
          </div>
          {chosen.length > MAX_PLAYERS && <p className="vg-warn">{t`${MAX_PLAYERS} joueurs au plus.`}</p>}
          <button
            type="button"
            className="vg-button is-primary"
            disabled={chosen.length === 0 || chosen.length > MAX_PLAYERS}
            onClick={() => void send('StartYams', chosen)}
          >
            {t`Commencer la partie`}
          </button>
          <p className="vg-quiet">{t`Le premier joueur est tiré au sort.`}</p>
        </section>
        <section aria-labelledby="arrive">
          <h2 id="arrive">{t`Il manque quelqu'un ?`}</h2>
          <div className="invitation">
            <QrCode text={room.joinAddress} label={t`QR code pour rejoindre la table`} />
            <p>{t`Scanne ce code avec son téléphone : son nom apparaît dans la liste.`}</p>
          </div>
        </section>
      </main>
    </div>
  );
}
