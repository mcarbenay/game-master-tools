import { useState, type ReactNode } from 'react';
import type { Remote } from '../ambiance/useRemote';
import { QrCode } from '../people/QrCode';
import type { RoomState } from '../people/types';
import { t } from '../i18n';

interface Props {
  room: RoomState;
  remote: Remote;
  onClose: () => void;
  title: string;
  min: number;
  max: number;
  /** What else this game asks for. */
  children?: ReactNode;
  /** Who begins, and the like. */
  note: string;
  /** @param players Ids, in the order of their turns. */
  onStart: (players: string[]) => void;
}

/** Who plays. Those whose phone is on are already chosen, and others may still arrive. */
export function GameSetup({ room, remote, onClose, title, min, max, children, note, onStart }: Props) {
  const { connected, error } = remote;
  const [choices, setChoices] = useState<Record<string, boolean>>({});
  const plays = (id: string, name: string) => choices[id] ?? room.present.includes(name);
  /** Those moved up. The others follow, as they come. */
  const [order, setOrder] = useState<string[]>([]);
  const place = (id: string) => (order.includes(id) ? order.indexOf(id) : order.length);
  const people = [...remote.people].sort((a, b) => place(a.id) - place(b.id));
  const chosen = people.filter((person) => plays(person.id, person.name)).map((person) => person.id);

  const moveUp = (index: number) => {
    const ids = people.map((person) => person.id);
    [ids[index - 1], ids[index]] = [ids[index], ids[index - 1]];
    setOrder(ids);
  };

  return (
    <div className="home vg">
      <header className="vg-tablebar">
        <img className="vg-emblem" src="/emblem.svg" alt="" />
        <h1 className="vg-name">{title}</h1>
        <button type="button" className="vg-button" onClick={onClose}>
          {t`Choisir un autre jeu`}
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
          <ol className="game-players">
            {people.map(({ id, name }, index) => (
              <li key={id}>
                <label className="vg-check">
                  <input type="checkbox" checked={plays(id, name)} onChange={(event) => setChoices({ ...choices, [id]: event.target.checked })} />
                  <span>
                    {name} {!room.present.includes(name) && <span className="vg-quiet">{t`(pas connecté)`}</span>}
                  </span>
                </label>
                {index > 0 && (
                  <button type="button" className="vg-link" aria-label={t`Monter : ${name}`} onClick={() => moveUp(index)}>
                    {t`Monter`}
                  </button>
                )}
              </li>
            ))}
          </ol>
          <p className="vg-quiet">{t`Range les joueurs dans l'ordre autour de la table.`}</p>
          {children}
          {chosen.length > max && <p className="vg-warn">{t`${max} joueurs au plus.`}</p>}
          {chosen.length < min && <p className="vg-warn">{t`${min} joueurs au moins.`}</p>}
          <button
            type="button"
            className="vg-button is-primary"
            disabled={chosen.length < min || chosen.length > max}
            onClick={() => onStart(chosen)}
          >
            {t`Commencer la partie`}
          </button>
          <p className="vg-quiet">{note}</p>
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
