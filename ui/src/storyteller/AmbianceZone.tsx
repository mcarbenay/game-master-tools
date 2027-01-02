import { useState } from 'react';
import { Icon } from '../ambiance/Icon';
import { matches } from '../ambiance/search';
import { Slider } from '../ambiance/Slider';
import type { AppState, LightsState, Scene, Sound } from '../ambiance/types';
import type { Send } from '../ambiance/useRemote';
import { LightPanel } from './LightPanel';
import { ScenarioPicker } from './ScenarioPicker';
import type { TimerState } from '../table/types';
import { TimerPanel } from './TimerPanel';
import type { Story } from './useStory';
import { t } from '../i18n';

const MAX_RESULTS = 12;

interface Props {
  state: AppState;
  timer: TimerState | null;
  lights: LightsState;
  story: Story;
  scenes: Scene[];
  sounds: Sound[];
  editing: boolean;
  onEditing: (editing: boolean) => void;
  onLibrary: () => void;
  onEdit: (scene: Scene | null) => void;
  send: Send;
}

/** Only the sound that the current scene needs, with large effects. */
export function AmbianceZone({ state, timer, lights, story, scenes, sounds, editing, onEditing, onLibrary, onEdit, send }: Props) {
  const [unfolded, setUnfolded] = useState(false);
  const [search, setSearch] = useState('');

  const playing = scenes.find((s) => s.id === state.sceneId);
  const others = story.scenes.filter((s) => s !== story.current);
  // Before the first scene, and to modify them, the scenes of the scenario are what we need.
  const showOthers = unfolded || editing || !story.current;
  const silent = !state.music && state.ambiences.length === 0;

  const byId = new Map(sounds.map((s) => [s.id, s]));
  const find = (ids: string[]) => ids.flatMap((id) => byId.get(id) ?? []);
  const effects = sounds.filter((s) => s.category === 'effect');
  const sceneEffects = find(playing?.effects ?? []);
  const favorites = effects.filter((s) => s.favorite);
  const found = search.trim() ? effects.filter((s) => matches(s, search)) : [];

  const activate = (scene: Scene) => {
    if (scene.scenario) setUnfolded(false);
    void send('ActivateScene', scene.id);
  };

  const sceneList = (list: Scene[]) => (
    <ul className="scenes">
      {list.map((scene) => (
        <li key={scene.id} className="scene" data-silent={silent}>
          <button
            type="button"
            className="vg-button"
            aria-pressed={scene.id === state.sceneId}
            onClick={() => activate(scene)}
          >
            {scene.name}
          </button>
          {editing && !scene.locked && (
            <button
              type="button"
              className="vg-button is-icon"
              aria-label={t`Modifier la scène ${scene.name}`}
              onClick={() => onEdit(scene)}
            >
              <Icon name="edit" />
            </button>
          )}
        </li>
      ))}
    </ul>
  );

  const pads = (list: Sound[], size: string) => (
    <div className={`effect-pads vg-sound-effect ${size}`}>
      {list.map((sound) => (
        <button
          key={sound.id}
          type="button"
          className="vg-pad"
          data-playing={state.effects.includes(sound.id)}
          onClick={() => void send('PlayEffect', sound.id)}
        >
          {sound.name}
        </button>
      ))}
    </div>
  );

  return (
    <section className="zone-body" aria-label={t`Ambiance`}>
      <div className="scene-bar">
        {story.current && (
          <div className="stack-tight">
            <h2 className="label">{t`Scène en cours`}</h2>
            {sceneList([story.current])}
          </div>
        )}
        {story.generic.length > 0 && (
          <div className="stack-tight">
            <h2 className="label">{t`Ça part en vrille ?`}</h2>
            {sceneList(story.generic)}
          </div>
        )}
        <div className="scene-links">
          {story.current && !editing && (
            <button type="button" className="vg-link" aria-expanded={unfolded} onClick={() => setUnfolded(!unfolded)}>
              {unfolded ? t`Masquer les autres scènes` : t`Autres scènes`}
            </button>
          )}
          <button type="button" className="vg-link" onClick={onLibrary}>
            {t`Tous les sons`}
          </button>
          <button type="button" className="vg-link" aria-pressed={editing} onClick={() => onEditing(!editing)}>
            {editing ? t`Terminer` : t`Modifier`}
          </button>
          {(editing || scenes.length === 0) && (
            <button type="button" className="vg-link" onClick={() => onEdit(null)}>
              {t`Nouvelle scène`}
            </button>
          )}
        </div>
        {showOthers && (others.length > 0 || story.scenarios.length > 1) && (
          <div className="other-scenes">
            <ScenarioPicker story={story} />
            {sceneList(others)}
          </div>
        )}
        {scenes.length === 0 && (
          <p className="vg-quiet">
            {t`Lance une musique et des sons de fond dans « Tous les sons », puis crée une scène : elle reprendra ce qui joue.`}
          </p>
        )}
      </div>

      <div className="mix">
        <div className="mix-effects">
          <h2 className="label">{t`Effets de la scène`}</h2>
          {sceneEffects.length > 0 ? (
            pads(sceneEffects, 'is-large')
          ) : (
            <p className="vg-quiet">
              {playing?.locked
                ? t`Cette scène n'a pas d'effet. Tu peux en ajouter dans l'atelier, ou chercher ci-dessous.`
                : playing
                  ? t`Cette scène n'a pas encore d'effet. Touche « Modifier » pour en ajouter.`
                  : t`Lance une scène pour voir ses effets.`}
            </p>
          )}
          <h2 className="label">{t`Favoris`}</h2>
          {favorites.length > 0 ? (
            pads(favorites, 'is-small')
          ) : (
            <p className="vg-quiet">
              {t`Touche « Modifier », puis « Tous les sons », et marque tes effets favoris : ils resteront ici.`}
            </p>
          )}
          <h2 id="all-effects" className="label">
            {t`Tous les effets`}
          </h2>
          <input
            type="search"
            className="vg-input"
            aria-labelledby="all-effects"
            placeholder={t`Chercher un effet`}
            value={search}
            onChange={(event) => setSearch(event.target.value)}
          />
          {found.length > 0 && pads(found.slice(0, MAX_RESULTS), 'is-small')}
          {search.trim() !== '' && found.length === 0 && <p className="vg-quiet">{t`Aucun effet ne porte ce nom.`}</p>}
          {found.length > MAX_RESULTS && (
            <p className="vg-quiet">{t`Et ${found.length - MAX_RESULTS} autres : précise le nom.`}</p>
          )}
        </div>

        <div className="mix-now">
          <h2 className="label">{t`En cours`}</h2>
          {find(state.music ? [state.music.soundId] : []).map((sound) => (
            <Level key={sound.id} sound={sound} send={send} onStop={() => void send('StopMusic')}>
              <button
                type="button"
                className="vg-button is-icon"
                aria-label={t`Répéter la musique`}
                aria-pressed={state.loopMusic}
                onClick={() => void send('SetLoopMusic', !state.loopMusic)}
              >
                <Icon name="loop" />
              </button>
            </Level>
          ))}
          {find(state.ambiences).map((sound) => (
            <Level key={sound.id} sound={sound} send={send} onStop={() => void send('SetAmbience', sound.id, false)} />
          ))}
          {silent && <p className="vg-quiet level">{t`Rien ne joue pour le moment.`}</p>}
          <div className="level is-master">
            <strong>{t`Volume général`}</strong>
            <Slider
              label={t`Volume général`}
              value={state.volumes.master}
              onChange={(value) => void send('SetVolume', 'master', value)}
            />
          </div>
          {lights.lamps.some((lamp) => lamp.uses.length > 0) && <LightPanel lights={lights} send={send} />}
          <h2 className="label">{t`Minuteur`}</h2>
          <TimerPanel timer={timer} send={send} compact />
        </div>
      </div>
    </section>
  );
}

interface LevelProps {
  sound: Sound;
  send: Send;
  onStop: () => void;
  children?: React.ReactNode;
}

function Level({ sound, send, onStop, children }: LevelProps) {
  return (
    <div className={`level vg-sound-${sound.category}`}>
      <strong>{sound.name}</strong>
      {children}
      <button type="button" className="vg-button is-icon" aria-label={t`Arrêter ${sound.name}`} onClick={onStop}>
        <Icon name="stop" />
      </button>
      <Slider
        label={t`Volume : ${sound.name}`}
        value={sound.volume}
        onChange={(value) => void send('SetSoundVolume', sound.id, value)}
      />
    </div>
  );
}
