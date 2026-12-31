import { useState } from 'react';
import type { AppState } from '../ambiance/types';
import type { Remote } from '../ambiance/useRemote';
import { QrCode } from '../people/QrCode';
import type { RoomState, ScreenMode } from '../people/types';
import { UpdatePanel } from '../updates/UpdatePanel';
import type { Updates } from '../updates/useUpdates';
import { PlayerRow } from './PlayerRow';

const DEFAULT_OUTPUT = '';

const modes: { id: ScreenMode; label: string }[] = [
  { id: 'scene', label: 'Scène' },
  { id: 'join', label: 'QR code' },
  { id: 'black', label: 'Noir' },
];

interface Props {
  remote: Remote;
  state: AppState;
  updates: Updates;
  room: RoomState;
  onClose: () => void;
}

/** Everything that is not needed at each moment of the game, on a page of its own. */
export function SettingsScreen({ remote, state, updates, room, onClose }: Props) {
  const { people, send, ask, connected, error } = remote;
  const [invitation, setInvitation] = useState<string | null>(null);
  const [leaving, setLeaving] = useState(false);
  const { output } = state;
  const missing = output.selected !== null && !output.available.includes(output.selected);
  const players = people.filter((p) => !p.gameMaster);
  const playing = room.playing !== null;

  return (
    <div className="home vg">
      <header className="vg-tablebar">
        <img className="vg-emblem" src="/embleme.svg" alt="" />
        <h1 className="vg-name">Réglages</h1>
        <button type="button" className="vg-button is-primary" onClick={onClose}>
          {playing ? 'Revenir au jeu' : "Revenir à l'accueil"}
        </button>
      </header>
      <main className="settings-page">
        {(!connected || error) && (
          <div className="vg-notice" role="alert">
            <p>{error ?? 'Connexion perdue. Nouvelle tentative en cours…'}</p>
          </div>
        )}

        <section aria-labelledby="players">
          <h2 id="players">Joueurs</h2>
          <ul className="people">
            {players.map((player) => (
              <PlayerRow key={player.id} player={player} present={room.present.includes(player.name)} send={send} />
            ))}
            {players.length === 0 && (
              <li className="vg-quiet">
                Aucun joueur pour l'instant. Ils arrivent avec le QR code de l'écran partagé.
              </li>
            )}
          </ul>
        </section>

        <section aria-labelledby="screen">
          <h2 id="screen">Écran partagé</h2>
          <p className="vg-quiet">À ouvrir sur la télé : {room.joinAddress}ecran</p>
          {playing && (
            <div className="vg-segments" role="group" aria-label="Ce que montre l'écran partagé">
              {modes.map((mode) => (
                <button
                  key={mode.id}
                  type="button"
                  className="vg-button"
                  aria-pressed={room.screen === mode.id}
                  onClick={() => void send('SetScreen', mode.id)}
                >
                  {mode.label}
                </button>
              ))}
            </div>
          )}
        </section>

        <section aria-labelledby="sound">
          <h2 id="sound">Son</h2>
          <label className="vg-field">
            Sortie audio
            <select
              className="vg-input"
              value={output.selected ?? DEFAULT_OUTPUT}
              onChange={(event) => void send('SelectOutput', event.target.value || null)}
            >
              <option value={DEFAULT_OUTPUT}>Celle du système</option>
              {missing && <option value={output.selected!}>{output.selected} (débranchée)</option>}
              {output.available.map((name) => (
                <option key={name} value={name}>
                  {name}
                </option>
              ))}
            </select>
          </label>
          <div>
            <button type="button" className="vg-button" onClick={() => void send('Rescan')}>
              Relire les dossiers de sons
            </button>
          </div>
        </section>

        <section aria-labelledby="devices">
          <h2 id="devices">Tablettes du MJ</h2>
          {invitation ? (
            <div className="invitation">
              <QrCode text={invitation} label="QR code pour ajouter une tablette au MJ" />
              <div>
                <p>Scanne ce code avec l'autre tablette. Il sert une seule fois, pendant 5 minutes.</p>
                <button type="button" className="vg-button" onClick={() => setInvitation(null)}>
                  Masquer le code
                </button>
              </div>
            </div>
          ) : (
            <div>
              <button
                type="button"
                className="vg-button"
                onClick={() => void ask<string>('InviteDevice').then(setInvitation)}
              >
                Ajouter une tablette
              </button>
            </div>
          )}
        </section>

        <section aria-labelledby="version">
          <h2 id="version">Mise à jour</h2>
          <UpdatePanel {...updates} />
        </section>

        {playing && (
          <section aria-labelledby="game">
            <h2 id="game">Partie en cours</h2>
            <div className="campaign-actions">
              {leaving ? (
                <>
                  <button type="button" className="vg-button is-danger" onClick={() => void send('CloseGame')}>
                    Couper le son et quitter
                  </button>
                  <button type="button" className="vg-link" onClick={() => setLeaving(false)}>
                    Annuler
                  </button>
                </>
              ) : (
                <button type="button" className="vg-button" onClick={() => setLeaving(true)}>
                  Quitter la partie
                </button>
              )}
            </div>
          </section>
        )}
      </main>
    </div>
  );
}
