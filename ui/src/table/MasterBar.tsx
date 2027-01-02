import { Icon } from '../ambiance/Icon';
import type { Remote } from '../ambiance/useRemote';
import { t } from '../i18n';

export type Place = 'play' | 'teams' | 'settings';

interface Props {
  place: Place;
  onPlace: (place: Place) => void;
  /** A game waits behind these pages. */
  playing: boolean;
  updateReady: boolean;
  remote: Remote;
}

/** Above every page of the game master, except the game itself. */
export function MasterBar({ place, onPlace, playing, updateReady, remote }: Props) {
  const { locks, send, connected, error } = remote;
  const link = (id: Place, name: string, badge?: string) => (
    <button
      type="button"
      aria-current={place === id ? 'page' : undefined}
      aria-label={badge ? `${name}, ${badge}` : undefined}
      data-badge={badge !== undefined}
      onClick={() => onPlace(id)}
    >
      {name}
    </button>
  );
  return (
    <>
      <header className="master-bar">
        <img className="emblem" src="/emblem.svg" alt="" />
        <img className="wordmark" src="/viginti.svg" alt="Viginti" />
        <nav aria-label={t`Pages`}>
          {link('play', playing ? t`Revenir au jeu` : t`Jouer`)}
          {link('teams', t`Équipes`)}
          {link('settings', t`Réglages`, updateReady ? t`mise à jour disponible` : undefined)}
        </nav>
        {locks.tableCode && !playing && (
          <button type="button" className="lock" aria-label={t`Verrouiller la table`} onClick={() => void send('LockTable')}>
            <Icon name="lock" />
            <span>{t`Verrouiller la table`}</span>
          </button>
        )}
      </header>
      {(!connected || error) && (
        <p className="master-problem" role="alert">
          {error ?? t`Connexion perdue. Nouvelle tentative en cours…`}
        </p>
      )}
    </>
  );
}
