import { useRef, useState, type ReactNode } from 'react';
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

const shown: Record<ScreenMode, string> = {
  scene: t`Montre la scène`,
  map: t`Montre la carte`,
  join: t`Montre le QR code`,
  black: t`Écran noir`,
};

type Topic = 'team' | 'screen' | 'sound' | 'lights' | 'games' | 'devices' | 'codes' | 'version';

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
  const { people, send, ask, locks, connected, error } = remote;
  const [invitation, setInvitation] = useState<string | null>(null);
  const [leaving, setLeaving] = useState(false);
  const [topic, setTopic] = useState<Topic>(updates.status?.available ? 'version' : 'team');
  const content = useRef<HTMLElement>(null);
  const { output } = state;
  const missing = output.selected !== null && !output.available.includes(output.selected);
  const players = people.filter((p) => !p.gameMaster);
  const playing = room.playing !== null;

  const here = players.filter((player) => room.present.includes(player.name)).length;
  const { lamps } = remote.lights;
  const lost = lamps.filter((lamp) => !lamp.reachable).map((lamp) => lamp.name);
  const { cooldown } = characters.voices;
  const { status } = updates;

  if (preparing && table && team) {
    return (
      <TeamScreen
        team={team}
        table={table}
        remote={remote}
        closeLabel={t`Revenir aux réglages`}
        onClose={() => setPreparing(false)}
      />
    );
  }

  const open = (next: Topic) => {
    setTopic(next);
    // On a phone, it opens under the summaries.
    requestAnimationFrame(() => content.current?.scrollIntoView({ block: 'start' }));
  };
  const summary = (id: Topic, title: string, first: ReactNode, second?: ReactNode) => (
    <button type="button" className="vg-zone" aria-expanded={topic === id} onClick={() => open(id)}>
      <strong>{title}</strong>
      <span>{first}</span>
      {second && <span className="vg-quiet">{second}</span>}
    </button>
  );
  const page = (title: string, children: ReactNode) => (
    <section className="zone-body" aria-labelledby="topic">
      <h2 id="topic">{title}</h2>
      {children}
    </section>
  );

  return (
    <div className="storyteller settings vg">
      <header className="vg-tablebar">
        <img className="vg-emblem" src="/emblem.svg" alt="" />
        <h1 className="vg-name">{t`Réglages`}</h1>
        <button type="button" className="vg-button is-primary" onClick={onClose}>
          {playing ? t`Revenir au jeu` : t`Revenir à l'accueil`}
        </button>
      </header>
      {(!connected || error) && (
        <div className="vg-notice" role="alert">
          <p>{error ?? t`Connexion perdue. Nouvelle tentative en cours…`}</p>
        </div>
      )}
      <div className="zones">
        <nav aria-label={t`Réglages`}>
          {summary(
            'team',
            t`Équipe et joueurs`,
            team?.name ?? t`Aucune équipe en jeu`,
            players.length === 0 ? t`Aucun joueur` : t`À table : ${here} sur ${players.length}`,
          )}
          {summary('screen', t`Écran partagé`, playing ? shown[room.screen] : t`Au repos`)}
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
          {summary('games', t`Jeux ajoutés`, remote.extras.packages.map((one) => one.name).join(', ') || t`Aucun jeu ajouté`)}
          {summary('devices', t`Tablettes et langue`, LANGUAGES[room.language])}
          {summary(
            'codes',
            t`Codes`,
            [locks.tableCode && t`Code de la table`, locks.privateCode && t`Code du contenu privé`].filter(Boolean).join(', ') ||
              t`Aucun code`,
          )}
          {summary(
            'version',
            t`Mise à jour`,
            status?.supported ? t`Version ${status.current}` : t`Version de développement.`,
            status?.available && t`La version ${status.available} est disponible.`,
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
          {topic === 'team' &&
            page(
              t`Équipe et joueurs`,
              <>
                {team && (
                  <div className="setting">
                    <span>
                      <strong>{team.name}</strong>
                      <span className="vg-quiet">{t`Les personnages, leurs joueurs, leurs images et leurs sons.`}</span>
                    </span>
                    <button type="button" className="vg-button" onClick={() => setPreparing(true)}>
                      {t`Préparer l'équipe`}
                    </button>
                  </div>
                )}
                <h3>{t`Joueurs`}</h3>
                <ul className="people">
                  {players.map((player) => (
                    <PlayerRow
                      key={player.id}
                      player={player}
                      present={room.present.includes(player.name)}
                      send={send}
                    />
                  ))}
                  {players.length === 0 && (
                    <li className="vg-quiet">
                      {t`Aucun joueur pour l'instant. Ils arrivent avec le QR code de l'écran partagé.`}
                    </li>
                  )}
                </ul>
              </>,
            )}
          {topic === 'screen' &&
            page(
              t`Écran partagé`,
              <>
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
              </>,
            )}
          {topic === 'sound' &&
            page(
              t`Son`,
              <>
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
              </>,
            )}
          {topic === 'lights' && page(t`Lumière`, <LampSettings lights={remote.lights} send={send} ask={ask} />)}
          {topic === 'games' && page(t`Jeux ajoutés`, <ExtraSettings extras={remote.extras} send={send} />)}
          {topic === 'codes' && page(t`Codes`, <CodeSettings locks={locks} send={send} />)}
          {topic === 'devices' &&
            page(
              t`Tablettes et langue`,
              <>
                <h3>{t`Tablettes du MJ`}</h3>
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
                <h3>{t`Langue`}</h3>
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
              </>,
            )}
          {topic === 'version' && page(t`Mise à jour`, <UpdatePanel {...updates} />)}
        </main>
      </div>
    </div>
  );
}
