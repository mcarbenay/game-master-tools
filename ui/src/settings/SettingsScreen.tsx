import { useState } from 'react';
import type { AppState } from '../ambiance/types';
import type { Remote } from '../ambiance/useRemote';
import { QrCode } from '../people/QrCode';
import type { RoomState, ScreenMode } from '../people/types';
import { SoundCooldown } from '../teams/PlayersSounds';
import { TeamScreen } from '../teams/TeamScreen';
import { UpdatePanel } from '../updates/UpdatePanel';
import type { Updates } from '../updates/useUpdates';
import { ExtraSettings } from '../extras/ExtraSettings';
import { CodeSettings } from '../locks/CodeSettings';
import { LampSettings } from './LampSettings';
import { PlayerRow } from './PlayerRow';
import { LANGUAGES, t } from '../i18n';

const DEFAULT_OUTPUT = '';

const modes: { id: ScreenMode; label: string }[] = [
  { id: 'scene', label: t`Scène` },
  { id: 'join', label: t`QR code` },
  { id: 'black', label: t`Noir` },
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
  const [preparing, setPreparing] = useState(false);
  const { table, characters } = remote;
  const team = table?.teams.find((one) => one.id === characters.teamId);
  const { people, send, ask, connected, error } = remote;
  const [invitation, setInvitation] = useState<string | null>(null);
  const [leaving, setLeaving] = useState(false);
  const { output } = state;
  const missing = output.selected !== null && !output.available.includes(output.selected);
  const players = people.filter((p) => !p.gameMaster);
  const playing = room.playing !== null;

  if (preparing && table && team) {
    return <TeamScreen team={team} table={table} remote={remote} closeLabel={t`Revenir aux réglages`} onClose={() => setPreparing(false)} />;
  }

  return (
    <div className="home vg">
      <header className="vg-tablebar">
        <img className="vg-emblem" src="/emblem.svg" alt="" />
        <h1 className="vg-name">{t`Réglages`}</h1>
        <button type="button" className="vg-button is-primary" onClick={onClose}>
          {playing ? t`Revenir au jeu` : t`Revenir à l'accueil`}
        </button>
      </header>
      <main className="settings-page">
        {(!connected || error) && (
          <div className="vg-notice" role="alert">
            <p>{error ?? t`Connexion perdue. Nouvelle tentative en cours…`}</p>
          </div>
        )}

        {team && (
          <section aria-labelledby="team">
            <h2 id="team">{t`Équipe`}</h2>
            <p className="vg-quiet">{t`Les personnages, leurs joueurs, leurs images et leurs sons.`}</p>
            <div>
              <button type="button" className="vg-button" onClick={() => setPreparing(true)}>
                {t`Préparer « ${team.name} »`}
              </button>
            </div>
          </section>
        )}

        <section aria-labelledby="players">
          <h2 id="players">{t`Joueurs`}</h2>
          <ul className="people">
            {players.map((player) => (
              <PlayerRow key={player.id} player={player} present={room.present.includes(player.name)} send={send} />
            ))}
            {players.length === 0 && (
              <li className="vg-quiet">
                {t`Aucun joueur pour l'instant. Ils arrivent avec le QR code de l'écran partagé.`}
              </li>
            )}
          </ul>
        </section>

        <section aria-labelledby="screen">
          <h2 id="screen">{t`Écran partagé`}</h2>
          <p className="vg-quiet">{t`À ouvrir sur la télé : ${`${room.joinAddress}screen`}`}</p>
          {playing && (
            <div className="vg-segments" role="group" aria-label={t`Ce que montre l'écran partagé`}>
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
          <h2 id="sound">{t`Son`}</h2>
          <label className="vg-field">
            {t`Sortie audio`}
            <select
              className="vg-input"
              value={output.selected ?? DEFAULT_OUTPUT}
              onChange={(event) => void send('SelectOutput', event.target.value || null)}
            >
              <option value={DEFAULT_OUTPUT}>{t`Celle du système`}</option>
              {missing && <option value={output.selected!}>{t`${output.selected} (débranchée)`}</option>}
              {output.available.map((name) => (
                <option key={name} value={name}>
                  {name}
                </option>
              ))}
            </select>
          </label>
          <SoundCooldown seconds={characters.voices.cooldown} send={send} />
          <div>
            <button type="button" className="vg-button" onClick={() => void send('Rescan')}>
              {t`Relire les dossiers de sons`}
            </button>
          </div>
        </section>

        <LampSettings lights={remote.lights} send={send} ask={ask} />

        <ExtraSettings extras={remote.extras} send={send} />

        <section aria-labelledby="devices">
          <h2 id="devices">{t`Tablettes du MJ`}</h2>
          {invitation ? (
            <div className="invitation">
              <QrCode text={invitation} label={t`QR code pour ajouter une tablette au MJ`} />
              <div>
                <p>{t`Scanne ce code avec l'autre tablette. Il sert une seule fois, pendant 5 minutes.`}</p>
                <button type="button" className="vg-button" onClick={() => setInvitation(null)}>
                  {t`Masquer le code`}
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
                {t`Ajouter une tablette`}
              </button>
            </div>
          )}
        </section>

        <CodeSettings locks={remote.locks} send={send} />

        <section aria-labelledby="language">
          <h2 id="language">{t`Langue`}</h2>
          <label className="vg-field">
            {t`Langue de tous les écrans de la table`}
            <select
              className="vg-input"
              value={room.language}
              onChange={(event) => void send('SetLanguage', event.target.value)}
            >
              {Object.entries(LANGUAGES).map(([id, label]) => (
                <option key={id} value={id}>
                  {label}
                </option>
              ))}
            </select>
          </label>
        </section>

        <section aria-labelledby="version">
          <h2 id="version">{t`Mise à jour`}</h2>
          <UpdatePanel {...updates} />
        </section>

        {playing && (
          <section aria-labelledby="game">
            <h2 id="game">{t`Partie en cours`}</h2>
            <div className="campaign-actions">
              {leaving ? (
                <>
                  <button type="button" className="vg-button is-danger" onClick={() => void send('CloseGame')}>
                    {t`Couper le son et quitter`}
                  </button>
                  <button type="button" className="vg-link" onClick={() => setLeaving(false)}>
                    {t`Annuler`}
                  </button>
                </>
              ) : (
                <button type="button" className="vg-button" onClick={() => setLeaving(true)}>
                  {t`Quitter la partie`}
                </button>
              )}
            </div>
          </section>
        )}
      </main>
    </div>
  );
}
