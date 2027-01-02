import { useState, type CSSProperties, type ReactNode } from 'react';
import { QrCode } from '../people/QrCode';
import { t } from '../i18n';
import type { SetupProps } from './catalog';

interface Props extends SetupProps {
  title: string;
  min: number;
  max: number;
  /** Those who face each other play together. */
  partners?: boolean;
  /** What else this game asks for. */
  children?: ReactNode;
  /** Who begins, and the like. */
  note: string;
  /** @param players Ids, in the order of their turns. */
  onStart: (players: string[]) => void;
}

/** Who plays, and where they sit. Those whose phone is on are already there, and others may still arrive. */
export function GameSetup({ room, remote, picture, onClose, title, min, max, partners, children, note, onStart }: Props) {
  const [choices, setChoices] = useState<Record<string, boolean>>({});
  /** The places that were changed. The others follow, as they come. */
  const [order, setOrder] = useState<string[]>([]);
  const [held, setHeld] = useState<string | null>(null);

  const place = (id: string) => (order.includes(id) ? order.indexOf(id) : order.length);
  const people = [...remote.people].sort((a, b) => place(a.id) - place(b.id));
  // No more than the game allows, and the game master only takes a chair that is left.
  const wanted = people.filter((person) => choices[person.id]);
  const arrived = people
    .filter((person) => choices[person.id] === undefined && room.present.includes(person.name))
    .sort((a, b) => Number(a.gameMaster) - Number(b.gameMaster))
    .slice(0, Math.max(0, max - wanted.length));
  const seated = people.filter((person) => wanted.includes(person) || arrived.includes(person));
  const others = people.filter((person) => !seated.includes(person));
  const holding = seated.find((person) => person.id === held);
  const paired = partners && seated.length === max;

  const touch = (id: string) => {
    if (holding && holding.id !== id) {
      const ids = people.map((person) => (person.id === id ? holding.id : person.id === holding.id ? id : person.id));
      setOrder(ids);
    }
    setHeld(holding ? null : id);
  };
  const choose = (id: string, playing: boolean) => {
    setChoices({ ...choices, [id]: playing });
    setHeld(null);
  };

  return (
    <main className="page setup">
      <button type="button" className="back" onClick={onClose}>
        {t`Retour`}
      </button>
      <div className="setup-columns">
        <div>
          <div className="round-table">
            <div className="felt">{picture && <img src={picture} alt="" />}</div>
            <ol aria-label={t`Autour de la table`}>
              {seated.map(({ id, name }, index) => {
                // The first one is at the bottom, and the turns go clockwise.
                const angle = (2 * Math.PI * index) / seated.length;
                const partner = paired ? seated[(index + max / 2) % max] : undefined;
                return (
                  <li key={id} style={{ '--x': -Math.sin(angle), '--y': Math.cos(angle) } as CSSProperties}>
                    <button type="button" data-side={paired && index % 2 === 1} aria-pressed={id === held} onClick={() => touch(id)}>
                      {name}
                      {partner && <span>{t`avec ${partner.name}`}</span>}
                    </button>
                  </li>
                );
              })}
            </ol>
          </div>
          <div className="setup-others" role="status">
            {holding ? (
              <>
                <span>{t`Touche la personne avec qui ${holding.name} change de place.`}</span>
                <button type="button" className="vg-button" onClick={() => choose(holding.id, false)}>
                  {t`${holding.name} ne joue pas`}
                </button>
              </>
            ) : (
              others.length > 0 && (
                <>
                  <span className="vg-quiet">{t`Faire asseoir`}</span>
                  {others.map(({ id, name }) => (
                    <button key={id} type="button" className="vg-button" onClick={() => choose(id, true)}>
                      {name}
                      {!room.present.includes(name) && <span className="vg-quiet">{t`(pas connecté)`}</span>}
                    </button>
                  ))}
                </>
              )
            )}
          </div>
        </div>
        <section aria-labelledby="game">
          <h1 id="game" className="vg-name">
            {title}
          </h1>
          {seated.length > 1 && <p className="vg-quiet">{t`Touche deux joueurs pour échanger leurs places.`}</p>}
          {children}
          {seated.length > max && <p className="vg-warn">{t`${max} joueurs au plus.`}</p>}
          {seated.length < min && <p className="vg-warn">{min === 1 ? t`1 joueur au moins.` : t`${min} joueurs au moins.`}</p>}
          <button
            type="button"
            className="vg-button is-primary"
            disabled={seated.length < min || seated.length > max}
            onClick={() => onStart(seated.map((person) => person.id))}
          >
            {t`Commencer la partie`}
          </button>
          {note && <p className="vg-quiet">{note}</p>}
          <div className="arriving">
            <QrCode text={room.joinAddress} label={t`QR code pour rejoindre la table`} />
            <p className="vg-quiet">{t`Il manque quelqu'un ? Son téléphone scanne ce code, et son nom apparaît ici.`}</p>
          </div>
        </section>
      </div>
    </main>
  );
}
