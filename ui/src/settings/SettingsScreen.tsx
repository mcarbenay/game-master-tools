import { useRef, useState, type ReactNode } from 'react';
import type { AppState } from '../ambiance/types';
import type { Remote } from '../ambiance/useRemote';
import { QrCode } from '../people/QrCode';
import type { RoomState, ScreenMode } from '../people/types';
import { SoundCooldown } from '../teams/PlayersSounds';
import { UpdatePanel } from '../updates/UpdatePanel';
import type { Updates } from '../updates/useUpdates';
import { ExtraSettings } from '../extras/ExtraSettings';
import { CodeSettings } from '../locks/CodeSettings';
import { WorkshopAddress } from '../table/WorkshopAddress';
import { bare, type TableStatus } from '../table/types';
import { LampSettings } from './LampSettings';
import { PlayerRow } from './PlayerRow';
import { LANGUAGES, t } from '../i18n';

const DEFAULT_OUTPUT = '';

const modes: { id: ScreenMode; label: string }[] = [
  { id: 'scene', label: t`Scène` },
  { id: 'join', label: t`QR code` },
  { id: 'black', label: t`Noir` },
];

type Topic = 'screens' | 'sound' | 'lights' | 'workshop' | 'table';

interface Props {
  remote: Remote;
  state: AppState;
  table: TableStatus;
  updates: Updates;
  room: RoomState;
}

/** Everything that is not needed at each moment of the game, in five topics. */
export function SettingsScreen({ remote, state, table, updates, room }: Props) {
  const { people, send, ask, locks, characters, extras, lights } = remote;
  const [invitation, setInvitation] = useState<string | null>(null);
  const [leaving, setLeaving] = useState(false);
  const [topic, setTopic] = useState<Topic>(updates.status?.available ? 'table' : 'screens');
  const content = useRef<HTMLElement>(null);
  const { output } = state;
  const missing = output.selected !== null && !output.available.includes(output.selected);
  const players = people.filter((person) => !person.gameMaster);
  const here = players.filter((player) => room.present.includes(player.name)).length;
  const playing = table.active !== null;
  const { lamps } = lights;
  const lost = lamps.filter((lamp) => !lamp.reachable).map((lamp) => lamp.name);
  const { cooldown } = characters.voices;
  const { status } = updates;

  const summary = (id: Topic, title: string, first: ReactNode, second?: ReactNode) => (
    <button
      type="button"
      className="vg-zone"
      aria-expanded={topic === id}
      onClick={() => {
        setTopic(id);
        // On a phone, it opens under the summaries.
        requestAnimationFrame(() => content.current?.scrollIntoView({ block: 'start' }));
      }}
    >
      <strong>{title}</strong>
      <span>{first}</span>
      {second && <span className="vg-quiet">{second}</span>}
    </button>
  );
  const page = (title: string, children: ReactNode) => (
    <article className="settings" aria-labelledby="topic">
      <h1 id="topic">{title}</h1>
      {children}
    </article>
  );

  return (
    <div className="with-menu">
      <nav aria-label={t`Réglages`}>
        {summary(
          'screens',
          t`Écrans et joueurs`,
          players.length === 0 ? t`Aucun joueur` : t`À table : ${here} sur ${players.length}`,
        )}
        {summary(
          'sound',
          t`Son`,
          missing ? t`${output.selected} (débranchée)` : (output.selected ?? t`Sortie du système`),
          cooldown === 0 ? t`Sans attente entre deux sons` : t`${cooldown} s entre deux sons`,
        )}
        {summary(
          'lights',
          t`Lumière`,
          lamps.length === 0 ? t`Aucune lampe` : lamps.map((lamp) => lamp.name).join(', '),
          lost.length > 0 && t`Ne répond pas : ${lost.join(', ')}`,
        )}
        {summary(
          'workshop',
          t`Atelier et jeux ajoutés`,
          table.workshop ? bare(table.workshop) : t`Atelier pas encore relié`,
          extras.packages.map((one) => one.name).join(', ') || t`Aucun jeu ajouté`,
        )}
        {summary(
          'table',
          t`La table`,
          [
            LANGUAGES[room.language],
            locks.tableCode || locks.privateCode ? t`avec un code` : t`sans code`,
          ].join(', '),
          status?.available ? t`La version ${status.available} est disponible.` : t`Version ${room.version}`,
        )}
        {playing && (
          <div className="leave">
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
        )}
      </nav>
      <main ref={content}>
        {topic === 'screens' &&
          page(
            t`Écrans et joueurs`,
            <>
              <section>
                <h2>{t`Écran partagé`}</h2>
                <p>
                  {t`À ouvrir sur la télé`} <span className="vg-quiet address">{`${room.joinAddress}screen`}</span>
                </p>
                {room.playing !== null ? (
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
                ) : (
                  <p className="vg-quiet">{t`Entre deux parties, il montre le QR code pour rejoindre la table.`}</p>
                )}
              </section>
              <section>
                <h2>{t`Tablettes du MJ`}</h2>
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
              <section>
                <h2>{t`Joueurs`}</h2>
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
            </>,
          )}
        {topic === 'sound' &&
          page(
            t`Son`,
            <section>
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
              <SoundCooldown seconds={cooldown} send={send} />
              <div>
                <button type="button" className="vg-button" onClick={() => void send('Rescan')}>
                  {t`Relire les dossiers de sons`}
                </button>
              </div>
            </section>,
          )}
        {topic === 'lights' &&
          page(
            t`Lumière`,
            <section>
              <LampSettings lights={lights} send={send} ask={ask} />
            </section>,
          )}
        {topic === 'workshop' &&
          page(
            t`Atelier et jeux ajoutés`,
            <>
              <section>
                <h2>{t`Atelier`}</h2>
                <p className="vg-quiet">{t`Les campagnes en viennent, et les équipes y sont copiées toutes seules.`}</p>
                <WorkshopAddress key={table.workshop} address={table.workshop} send={send} />
              </section>
              <section>
                <h2>{t`Jeux ajoutés`}</h2>
                <ExtraSettings extras={extras} send={send} />
              </section>
            </>,
          )}
        {topic === 'table' &&
          page(
            t`La table`,
            <>
              <section>
                <h2>{t`Mise à jour`}</h2>
                <UpdatePanel {...updates} />
              </section>
              <section>
                <h2>{t`Langue`}</h2>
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
              <section>
                <h2>{t`Codes`}</h2>
                <CodeSettings locks={locks} send={send} />
              </section>
            </>,
          )}
      </main>
    </div>
  );
}
