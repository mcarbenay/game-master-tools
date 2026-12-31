import { useState } from 'react';
import { Icon } from './Icon';
import { Slider } from './Slider';
import { matches } from './search';
import type { AppState, Scene, Sound } from './types';
import type { Send } from './useRemote';

const MAX_RESULTS = 12;

interface Props {
  state: AppState;
  scenes: Scene[];
  sounds: Sound[];
  /** The settings are open: every scene can be modified. */
  editing: boolean;
  inCampaign: boolean;
  send: Send;
  onEdit: (scene: Scene | null, scenario: string | null) => void;
}

/** The screen used during a game: only what the current scene needs. */
export function PlayScreen({ state, scenes, sounds, editing, inCampaign, send, onEdit }: Props) {
  // Looking at another scenario lasts until the next scene of the story.
  const [picked, setPicked] = useState<{ name: string; during?: string } | null>(null);
  const [unfolded, setUnfolded] = useState(false);
  const [search, setSearch] = useState('');

  const current = scenes.find((s) => s.id === state.sceneId);
  const story = scenes.find((s) => s.id === state.storySceneId && s.scenario !== null);
  const scenarios = [...new Set(scenes.flatMap((s) => s.scenario ?? []))].sort((a, b) => a.localeCompare(b, 'fr'));
  const chosen = scenarios.find((name) => name === picked?.name && picked.during === story?.id);
  const scenario = chosen ?? story?.scenario ?? scenarios[0] ?? null;
  const others = scenes.filter((s) => s.scenario === scenario && s.scenario !== null && s !== story);
  const generic = scenes.filter((s) => s.scenario === null);
  // Before the first scene, and to modify them, the scenes of the scenario are what we need.
  const showOthers = unfolded || editing || !story;
  const silent = !state.music && state.ambiences.length === 0;

  const byId = new Map(sounds.map((s) => [s.id, s]));
  const find = (ids: string[]) => ids.flatMap((id) => byId.get(id) ?? []);
  const effects = sounds.filter((s) => s.category === 'effect');
  const sceneEffects = find(current?.effects ?? []);
  const favorites = effects.filter((s) => s.favorite);
  const found = search.trim() ? effects.filter((s) => matches(s, search)) : [];

  const activate = (scene: Scene) => {
    if (scene.scenario) setUnfolded(false);
    void send('ActivateScene', scene.id);
  };

  const sceneList = (list: Scene[]) => (
    <ul className="scenes">
      {list.map((scene) => (
        <li key={scene.id} className="scene" data-current={scene.id === state.sceneId} data-silent={silent}>
          <button type="button" aria-pressed={scene.id === state.sceneId} onClick={() => activate(scene)}>
            {scene.name}
          </button>
          {editing && !scene.locked && (
            <button
              type="button"
              className="icon"
              aria-label={`Modifier la scène ${scene.name}`}
              onClick={() => onEdit(scene, scene.scenario)}
            >
              <Icon name="edit" />
            </button>
          )}
        </li>
      ))}
    </ul>
  );

  const effectPads = (list: Sound[]) => (
    <ul className="pads">
      {list.map((sound) => (
        <li key={sound.id}>
          <button
            type="button"
            className="pad"
            data-playing={state.effects.includes(sound.id)}
            onClick={() => void send('PlayEffect', sound.id)}
          >
            {sound.name}
          </button>
        </li>
      ))}
    </ul>
  );

  return (
    <main className="play">
      <section aria-label="Scènes" className="scene-bar">
        {story && (
          <div className="scene-group">
            <h2>Ambiance de la scène</h2>
            {sceneList([story])}
          </div>
        )}
        {generic.length > 0 && (
          <div className="scene-group">
            <h2>Ambiances générales</h2>
            {sceneList(generic)}
          </div>
        )}
        <div className="scene-more">
          {story && !editing && (
            <button type="button" className="quiet" aria-expanded={unfolded} onClick={() => setUnfolded(!unfolded)}>
              {unfolded ? 'Masquer les autres scènes' : 'Autres scènes du scénario'}
            </button>
          )}
          {showOthers && scenarios.length > 1 && (
            <select
              aria-label="Scénario"
              value={scenario ?? ''}
              onChange={(event) => setPicked({ name: event.target.value, during: story?.id })}
            >
              {scenarios.map((name) => (
                <option key={name}>{name}</option>
              ))}
            </select>
          )}
          {showOthers && others.length > 0 && sceneList(others)}
          <button type="button" className="quiet" onClick={() => onEdit(null, inCampaign ? null : scenario)}>
            <Icon name="add" />
            Nouvelle scène
          </button>
        </div>
        {scenes.length === 0 && (
          <p className="empty">
            Lance une musique et des sons de fond dans « Sons », puis crée une scène : elle reprendra ce qui joue.
          </p>
        )}
      </section>

      <section aria-label="Effets" className="effect">
        <h2>{current ? `Effets : ${current.name}` : 'Effets de la scène'}</h2>
        {sceneEffects.length > 0 ? (
          effectPads(sceneEffects)
        ) : (
          <p className="empty">
            {current?.locked
              ? "Cette scène n'a pas d'effet. Tu peux en ajouter dans l'atelier, ou chercher ci-dessous."
              : current
                ? "Cette scène n'a pas encore d'effet. Ouvre les réglages, puis modifie-la pour en ajouter."
                : 'Lance une scène pour voir ses effets.'}
          </p>
        )}
        <h2>Favoris</h2>
        {favorites.length > 0 ? (
          effectPads(favorites)
        ) : (
          <p className="empty">Dans « Sons », ouvre les réglages et marque tes effets favoris : ils resteront ici.</p>
        )}
        <h2 id="all-effects">Tous les effets</h2>
        <input
          type="search"
          aria-labelledby="all-effects"
          placeholder="Chercher un effet"
          value={search}
          onChange={(event) => setSearch(event.target.value)}
        />
        {found.length > 0 && effectPads(found.slice(0, MAX_RESULTS))}
        {search.trim() !== '' && found.length === 0 && <p className="empty">Aucun effet ne porte ce nom.</p>}
        {found.length > MAX_RESULTS && (
          <p className="empty">Et {found.length - MAX_RESULTS} autres : précise le nom.</p>
        )}
      </section>

      <section aria-label="Sons en cours">
        <h2>En cours</h2>
        <div className="levels">
          {find(state.music ? [state.music.soundId] : []).map((sound) => (
            <Level key={sound.id} sound={sound} kind="music" send={send} />
          ))}
          {find(state.ambiences).map((sound) => (
            <Level key={sound.id} sound={sound} kind="ambience" send={send} />
          ))}
        </div>
        {silent && <p className="empty">Rien ne joue pour le moment.</p>}
      </section>
    </main>
  );
}

function Level({ sound, kind, send }: { sound: Sound; kind: 'music' | 'ambience'; send: Send }) {
  return (
    <div className={`level ${kind}`}>
      <span>{sound.name}</span>
      <button
        type="button"
        className="icon"
        aria-label={`Arrêter ${sound.name}`}
        onClick={() => void (kind === 'music' ? send('StopMusic') : send('SetAmbience', sound.id, false))}
      >
        <Icon name="stop" />
      </button>
      <Slider
        label={`Volume : ${sound.name}`}
        value={sound.volume}
        onChange={(value) => void send('SetSoundVolume', sound.id, value)}
      />
    </div>
  );
}
