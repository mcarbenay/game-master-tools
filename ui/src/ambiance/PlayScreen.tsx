import { useState } from 'react';
import { Icon } from './Icon';
import { Slider } from './Slider';
import type { AppState, Scene, Sound } from './types';
import type { Send } from './useRemote';

const SCENARIO_KEY = 'ambiance.scenario';

interface Props {
  state: AppState;
  scenes: Scene[];
  sounds: Sound[];
  send: Send;
  onEdit: (scene: Scene | null, scenario: string | null) => void;
}

/** The screen used during a game: only what the current scene needs. */
export function PlayScreen({ state, scenes, sounds, send, onEdit }: Props) {
  const [remembered, setRemembered] = useState(() => localStorage.getItem(SCENARIO_KEY));

  const scenarios = [...new Set(scenes.flatMap((s) => s.scenario ?? []))].sort((a, b) => a.localeCompare(b, 'fr'));
  const scenario = scenarios.find((name) => name === remembered) ?? scenarios[0] ?? null;
  const current = scenes.find((s) => s.id === state.sceneId);
  const silent = !state.music && state.ambiences.length === 0;

  const byId = new Map(sounds.map((s) => [s.id, s]));
  const find = (ids: string[]) => ids.flatMap((id) => byId.get(id) ?? []);
  const sceneEffects = find(current?.effects ?? []);
  const favorites = sounds.filter((s) => s.category === 'effect' && s.favorite);

  const pickScenario = (name: string) => {
    localStorage.setItem(SCENARIO_KEY, name);
    setRemembered(name);
  };

  const sceneList = (list: Scene[]) => (
    <ul className="scenes">
      {list.map((scene) => (
        <li key={scene.id} className="scene" data-current={scene.id === state.sceneId} data-silent={silent}>
          <button
            type="button"
            aria-pressed={scene.id === state.sceneId}
            onClick={() => void send('ActivateScene', scene.id)}
          >
            {scene.name}
          </button>
          <button
            type="button"
            className="icon"
            aria-label={`Modifier la scène ${scene.name}`}
            onClick={() => onEdit(scene, scene.scenario)}
          >
            <Icon name="edit" />
          </button>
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

  const generic = scenes.filter((s) => s.scenario === null);

  return (
    <main className="play">
      <section aria-label="Scènes">
        <div className="section-head">
          <h2>Scènes</h2>
          <button type="button" onClick={() => onEdit(null, scenario)}>
            <Icon name="add" />
            Nouvelle scène
          </button>
        </div>
        {scenes.length === 0 && (
          <p className="empty">
            Lance une musique et des sons de fond dans « Sons », puis crée une scène : elle reprendra ce qui joue.
          </p>
        )}
        {scenario && (
          <>
            <select aria-label="Scénario" value={scenario} onChange={(event) => pickScenario(event.target.value)}>
              {scenarios.map((name) => (
                <option key={name}>{name}</option>
              ))}
            </select>
            {sceneList(scenes.filter((s) => s.scenario === scenario))}
          </>
        )}
        {generic.length > 0 && (
          <>
            <h3>Passe-partout</h3>
            {sceneList(generic)}
          </>
        )}
      </section>

      <section aria-label="Effets" className="effect">
        <h2>{current ? `Effets : ${current.name}` : 'Effets de la scène'}</h2>
        {sceneEffects.length > 0 ? (
          effectPads(sceneEffects)
        ) : (
          <p className="empty">
            {current
              ? "Cette scène n'a pas encore d'effet. Modifie-la pour en ajouter."
              : 'Lance une scène pour voir ses effets.'}
          </p>
        )}
        <h3>Favoris</h3>
        {favorites.length > 0 ? (
          effectPads(favorites)
        ) : (
          <p className="empty">Dans « Sons », ouvre les réglages et marque tes effets favoris : ils resteront ici.</p>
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
