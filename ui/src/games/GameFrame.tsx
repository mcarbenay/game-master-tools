import { useState, type ReactNode } from 'react';
import { leave } from '../people/api';
import type { Person } from '../people/types';
import { t } from '../i18n';

export interface GameFrameProps {
  me: Person;
  problem: string;
  /** For a player: this device changes hands. */
  onLeft?: () => void;
  /** Both for the game master alone. */
  onSettings?: () => void;
  onQuit?: () => void;
}

interface Props extends GameFrameProps {
  title: string;
  /** Nothing is lost any more by leaving. */
  finished: boolean;
  /** What this device does. */
  children: ReactNode;
  /** What everyone sees, beside or under it. */
  aside: ReactNode;
}

/** Around every board game: the phone of a player, or the tablet of the game master, who may play too. */
export function GameFrame({ me, problem, onLeft, onSettings, onQuit, title, finished, children, aside }: Props) {
  const [leaving, setLeaving] = useState(false);
  return (
    <div className="game vg">
      {onSettings ? (
        <header className="vg-tablebar">
          <img className="vg-emblem" src="/emblem.svg" alt="" />
          <span className="vg-name">{title}</span>
          <div className="vg-group">
            <button type="button" className="vg-button" onClick={onSettings}>
              {t`Réglages`}
            </button>
            <button type="button" className="vg-button" aria-expanded={leaving} onClick={() => setLeaving(!leaving)}>
              {t`Quitter`}
            </button>
          </div>
        </header>
      ) : (
        <header className="vg-hero">
          <div>
            <p className="vg-name">{me.name}</p>
            <p className="vg-quiet">{title}</p>
          </div>
        </header>
      )}
      <main>
        <section className="game-play">
          {leaving && (
            <div className="vg-notice" role="alert">
              <p>{finished ? t`Revenir à l'accueil ?` : t`Quitter efface la partie en cours.`}</p>
              <button type="button" className="vg-button is-danger" onClick={onQuit}>
                {t`Quitter le jeu`}
              </button>
              <button type="button" className="vg-button" onClick={() => setLeaving(false)}>
                {t`Continuer à jouer`}
              </button>
            </div>
          )}
          {problem && <p className="notice">{problem}</p>}
          {children}
        </section>
        {aside}
        {onLeft && (
          <button type="button" className="vg-link" onClick={() => void leave().then(onLeft, () => {})}>
            {t`Ce n'est pas moi`}
          </button>
        )}
      </main>
    </div>
  );
}
