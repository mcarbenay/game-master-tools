import { useRef, useState, type ReactNode } from 'react';
import { Icon } from '../ambiance/Icon';
import { SceneEditor, sceneFromCurrentSound } from '../ambiance/SceneEditor';
import type { AppState, Scene } from '../ambiance/types';
import type { Remote } from '../ambiance/useRemote';
import type { RoomState, ScreenMode } from '../people/types';
import type { InstalledCampaign } from '../table/types';
import { signed, useSystem } from '../characters/useSystem';
import { ActionsZone } from './ActionsZone';
import { AmbianceZone } from './AmbianceZone';
import { CharactersZone } from './CharactersZone';
import { MapZone } from './MapZone';
import { SoundLibrary } from './SoundLibrary';
import { StoryZone } from './StoryZone';
import { TimerButton } from './TimerButton';
import { TimerPanel } from './TimerPanel';
import { UniverseZone } from './UniverseZone';
import { useCampaignTexts } from './useCampaignTexts';
import { useStory } from './useStory';
import { t } from '../i18n';

const shownToPlayers: Record<ScreenMode, string> = {
  scene: t`Les joueurs voient la scène`,
  map: t`Les joueurs voient la carte`,
  join: t`Les joueurs voient le QR code`,
  black: t`Écran noir`,
};

type Zone = 'story' | 'universe' | 'ambiance' | 'characters' | 'actions' | 'map';

interface Props {
  remote: Remote;
  state: AppState;
  /** The campaign being played, or null with the sounds of the table alone. */
  campaign: InstalledCampaign | null;
  updateReady: boolean;
  onSettings: () => void;
  room: RoomState;
}

/** The screen of the game master: immediate tools above, one open zone, the others summed up beside it. */
export function StorytellerScreen({ remote, state, campaign, updateReady, onSettings, room }: Props) {
  const { sounds, scenes, maps, characters, people, tools, lights, connected, error, send } = remote;
  const [zone, setZone] = useState<Zone>('ambiance');
  const [noting, setNoting] = useState(false);
  const [timing, setTiming] = useState(false);
  const [library, setLibrary] = useState(false);
  const [editing, setEditing] = useState(false);
  const [edited, setEdited] = useState<Scene | null>(null);
  const story = useStory(state, scenes);
  const texts = useCampaignTexts(campaign, connected, state.sceneId ?? story.current?.id, story.current?.id);
  const [entryId, setEntryId] = useState<string | null>(null);
  const content = useRef<HTMLElement>(null);

  const { output, music } = state;
  const missing = output.selected !== null && !output.available.includes(output.selected);
  const system = useSystem(characters.system);
  const { sheets, journal } = characters;
  const team = remote.table?.teams.find((one) => one.id === characters.teamId);
  const black = room.screen === 'black';
  const beforeBlack = useRef<ScreenMode>('scene');
  if (!black) beforeBlack.current = room.screen;
  const name = campaign?.name ?? t`Ambiance`;

  const soundName = (id: string) => sounds.find((s) => s.id === id)?.name ?? [];
  const heard = [...(music ? [music.soundId] : []), ...state.ambiences].flatMap(soundName).join(', ');

  const open = (next: Zone, note = false) => {
    setZone(next);
    setNoting(note);
    setLibrary(false);
    // On a phone, the zone opens under the summaries.
    requestAnimationFrame(() => content.current?.scrollIntoView({ block: 'start' }));
  };

  const openEntry = (id: string) => {
    setEntryId(id);
    open('universe');
  };

  if (edited) {
    return (
      <div className="app">
        <SceneEditor
          key={edited.id}
          initial={edited}
          scenarios={campaign ? null : story.scenarios}
          sounds={sounds}
          send={send}
          onClose={() => setEdited(null)}
        />
      </div>
    );
  }

  const summary = (id: Zone, title: string, first: ReactNode, second?: ReactNode) => (
    <button type="button" className="vg-zone" aria-expanded={zone === id} onClick={() => open(id)}>
      <strong>{title}</strong>
      <span>{first}</span>
      {second && <span className="vg-quiet">{second}</span>}
    </button>
  );

  return (
    <div className="storyteller vg">
      <header className="vg-tablebar">
        <button
          type="button"
          className="campaign-menu"
          aria-label={updateReady ? t`${name}, réglages, mise à jour disponible` : t`${name}, réglages`}
          data-badge={updateReady}
          onClick={onSettings}
        >
          <Icon name="menu" />
          <img className="vg-emblem" src="/emblem.svg" alt="" />
          <span className="vg-name">{name}</span>
        </button>
        <div className="tools">
          <button
            type="button"
            className="vg-button"
            aria-label={music?.paused ? t`Reprendre` : t`Pause`}
            aria-pressed={music?.paused ?? false}
            disabled={!music}
            onClick={() => void send('PauseMusic', !music?.paused)}
          >
            <Icon name={music?.paused ? 'play' : 'pause'} />
            <span>{music?.paused ? t`Reprendre` : t`Pause`}</span>
          </button>
          <button type="button" className="vg-button" aria-label={t`Règles`} disabled>
            <Icon name="rules" />
            <span>{t`Règles`}</span>
          </button>
          <button
            type="button"
            className="vg-button"
            aria-label={t`Note`}
            disabled={!characters.teamId}
            onClick={() => open('actions', true)}
          >
            <Icon name="edit" />
            <span>{t`Note`}</span>
          </button>
          <TimerButton timer={tools.timer} open={timing} onToggle={() => setTiming(!timing)} />
          <button
            type="button"
            className="vg-button"
            aria-label={t`Jet secret`}
            disabled={!characters.system}
            onClick={() => open('actions')}
          >
            <Icon name="die" />
            <span>{t`Jet secret`}</span>
          </button>
          <button
            type="button"
            className="vg-button"
            aria-label={t`Écran noir`}
            aria-pressed={black}
            onClick={() => void send('SetScreen', black ? beforeBlack.current : 'black')}
          >
            <Icon name="screen" />
            <span>{t`Écran noir`}</span>
          </button>
          <button
            type="button"
            className="vg-button is-stop"
            aria-label={t`Tout couper`}
            onClick={() => void send('Silence')}
          >
            <Icon name="mute" />
            <span>{t`Tout couper`}</span>
          </button>
        </div>
      </header>
      {timing && (
        <section className="card timer-pop" aria-label={t`Minuteur`}>
          <TimerPanel timer={tools.timer} send={send} />
          <button type="button" className="vg-button" onClick={() => setTiming(false)}>
            {t`Fermer`}
          </button>
        </section>
      )}

      <div role="status" className="notices">
        {!connected && <p className="notice">{t`Connexion perdue. Nouvelle tentative en cours…`}</p>}
        {connected && !output.active && <p className="notice">{t`Aucune sortie audio ne répond.`}</p>}
        {connected && output.active && missing && (
          <p className="notice">
            {t`${output.selected} est débranchée. Le son sort par ${output.active}.`}
          </p>
        )}
        {error && <p className="notice">{error}</p>}
      </div>

      <div className="zones">
        <nav aria-label={t`Zones de l'écran`}>
          {summary(
            'story',
            t`Scénario`,
            story.current?.name ?? story.scenario ?? t`Aucun scénario`,
            story.current && story.scenes.includes(story.current)
              ? t`Scène ${story.scenes.indexOf(story.current) + 1} sur ${story.scenes.length}`
              : story.scenes.length > 0 && t`Pas encore commencé`,
          )}
          {summary(
            'universe',
            t`Univers et PNJ`,
            campaign ? texts.summary : t`Aucune campagne`,
            texts.content?.session?.name,
          )}
          {summary(
            'ambiance',
            t`Ambiance`,
            scenes.find((s) => s.id === state.sceneId)?.name ?? t`Aucune scène`,
            heard || t`Silence`,
          )}
          {summary(
            'characters',
            t`Personnages`,
            sheets.length === 0 ? t`Aucun en jeu` : t`${sheets.length} en jeu`,
            !characters.system
              ? t`Pas de système de jeu`
              : sheets.filter((s) => s.penalty).map((s) => `${s.name} ${signed(s.penalty)}`).join(', '),
          )}
          {summary(
            'actions',
            t`Actions`,
            journal[0] ? t`${journal[0].roll} : ${journal[0].reading.total}` : t`Aucun jet`,
            sheets.some((s) => s.ask) && t`Jet attendu : ${sheets.filter((s) => s.ask).map((s) => s.name).join(', ')}`,
          )}
          {summary('map', t`Table virtuelle`, maps.open ? t`Carte : ${maps.open.name}` : t`Aucune carte`, room.pictures.length > 0 ? t`Les joueurs voient une image` : shownToPlayers[room.screen])}
        </nav>
        <main ref={content}>
          {zone === 'story' && (
            <StoryZone
              story={story}
              texts={texts}
              maps={maps.maps}
              onEntry={openEntry}
              send={send}
              played={characters.playedScenes}
              canNote={characters.teamId !== null}
            />
          )}
          {zone === 'universe' && (
            <UniverseZone
              texts={texts}
              playing={campaign !== null}
              selectedId={entryId}
              onSelect={setEntryId}
              shown={room.pictures}
              send={send}
            />
          )}
          {zone === 'ambiance' &&
            (library ? (
              <SoundLibrary
                state={state}
                sounds={sounds}
                editing={editing}
                onEditing={setEditing}
                onClose={() => setLibrary(false)}
                send={send}
              />
            ) : (
              <AmbianceZone
                timer={tools.timer}
                lights={lights}
                state={state}
                story={story}
                scenes={scenes}
                sounds={sounds}
                editing={editing}
                onEditing={setEditing}
                onLibrary={() => setLibrary(true)}
                onEdit={(scene) =>
                  setEdited(scene ?? sceneFromCurrentSound(state, sounds, campaign ? null : story.scenario))
                }
                send={send}
              />
            ))}
          {zone === 'characters' && (
            <CharactersZone characters={characters} states={maps.states} team={team} system={system} people={people} send={send} ask={remote.ask} state={state} room={room} />
          )}
          {zone === 'actions' && (
            <ActionsZone
              key={characters.system}
              characters={characters}
              system={system}
              send={send}
              ask={remote.ask}
              me={people.find((person) => person.gameMaster)?.id}
              noting={noting}
              counters={tools.counters}
            />
          )}
          {zone === 'map' && <MapZone room={room} maps={maps} send={send} />}
        </main>
      </div>
    </div>
  );
}
