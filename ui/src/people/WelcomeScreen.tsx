import { useEffect, useState } from 'react';
import { becomeGameMaster, join, listPlayers } from './api';
import type { RoomState } from './types';
import { t } from '../i18n';

interface Props {
  room: RoomState;
  /** What went wrong before arriving here, such as an outdated QR code. */
  problem: string;
  onArrived: () => void;
}

/** For a device that the table does not know yet. */
export function WelcomeScreen({ room, problem, onArrived }: Props) {
  const [known, setKnown] = useState<string[]>([]);
  const [name, setName] = useState('');
  const [refusal, setRefusal] = useState(problem);
  const [busy, setBusy] = useState(false);

  useEffect(() => {
    listPlayers().then(setKnown, () => {});
  }, [room]);

  const arrive = async (enter: () => Promise<unknown>) => {
    setBusy(true);
    setRefusal('');
    try {
      await enter();
      onArrived();
    } catch (error) {
      setRefusal(error instanceof Error ? error.message : t`Réessaie.`);
      setBusy(false);
    }
  };

  const asGameMaster = room.needsGameMaster;

  return (
    <main className="welcome vg">
      <img src="/emblem.svg" alt="Viginti" />
      <h1>{asGameMaster ? t`Cette table n'a pas encore de MJ` : t`Qui es-tu ?`}</h1>
      {asGameMaster && (
        <p className="vg-quiet">{t`Le MJ lance les parties et pilote le son. Les joueurs arrivent ensuite.`}</p>
      )}
      {refusal && (
        <div className="vg-notice" role="alert">
          <p>{refusal}</p>
        </div>
      )}
      {!asGameMaster && known.length > 0 && (
        <div className="welcome-names">
          {known.map((player) => (
            <button
              key={player}
              type="button"
              className="vg-button"
              disabled={busy}
              onClick={() => void arrive(() => join(player))}
            >
              {player}
            </button>
          ))}
        </div>
      )}
      <form
        onSubmit={(event) => {
          event.preventDefault();
          void arrive(() => (asGameMaster ? becomeGameMaster(name) : join(name)));
        }}
      >
        <label className="vg-field">
          {!asGameMaster && known.length > 0 ? t`Je ne suis pas dans la liste` : t`Ton nom`}
          <input
            className="vg-input"
            required
            maxLength={30}
            autoComplete="nickname"
            value={name}
            onChange={(event) => setName(event.target.value)}
          />
        </label>
        <button type="submit" className="vg-button is-primary" disabled={busy}>
          {asGameMaster ? t`Devenir le MJ` : t`Rejoindre la table`}
        </button>
      </form>
    </main>
  );
}
