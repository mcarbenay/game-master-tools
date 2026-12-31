import { useState } from 'react';
import type { Scene } from '../ambiance/types';
import type { Send } from '../ambiance/useRemote';
import { ScenarioPicker } from './ScenarioPicker';
import type { Story } from './useStory';

export function StoryZone({ story, send }: { story: Story; send: Send }) {
  const [selectedId, setSelectedId] = useState<string | null>(null);
  const { current, scenes, generic, scenario } = story;
  const selected = scenes.find((s) => s.id === selectedId) ?? scenes.find((s) => s === current) ?? scenes[0];
  const stateOf = (scene: Scene) => (scene === current ? 'En cours' : `Scène ${scenes.indexOf(scene) + 1}`);

  return (
    <section className="zone-body" aria-labelledby="zone-title">
      <div className="zone-head">
        <h2 id="zone-title">{scenario ?? 'Scénario'}</h2>
        <ScenarioPicker story={story} />
        <div className="vg-segments" role="group" aria-label="Forme du scénario">
          <button type="button" className="vg-button" aria-pressed="true">
            Fil
          </button>
          <button type="button" className="vg-button" disabled>
            Plan
          </button>
        </div>
      </div>
      <div className="zone-columns">
        <div className="stack">
          {scenes.length === 0 && <p className="vg-quiet">Aucune scène dans ce scénario.</p>}
          <ol className="thread">
            {scenes.map((scene) => (
              <li key={scene.id} data-current={scene === current}>
                <button
                  type="button"
                  className="vg-item"
                  aria-current={scene === selected || undefined}
                  onClick={() => setSelectedId(scene.id)}
                >
                  <strong>{scene.name}</strong>
                  <span className={scene === current ? 'vg-ready' : 'vg-quiet'}>{stateOf(scene)}</span>
                </button>
              </li>
            ))}
          </ol>
          {generic.length > 0 && (
            <div className="stack-tight">
              <h3 className="label">Étapes génériques, à lancer à tout moment</h3>
              <div className="vg-group">
                {generic.map((scene) => (
                  <button
                    key={scene.id}
                    type="button"
                    className="vg-button"
                    onClick={() => void send('ActivateScene', scene.id)}
                  >
                    {scene.name}
                  </button>
                ))}
              </div>
            </div>
          )}
          <fieldset className="card" disabled>
            <label className="vg-warn" htmlFor="derail">
              Ça part en vrille ?
            </label>
            <div className="input-row">
              <input id="derail" className="vg-input" placeholder="Que font-ils à la place ?" />
              <button type="button" className="vg-button">
                Improviser
              </button>
            </div>
          </fieldset>
        </div>
        {selected && (
          <div className="card">
            <div>
              <h3>{selected.name}</h3>
              <p className={selected === current ? 'vg-ready' : 'vg-quiet'}>{stateOf(selected)}</p>
            </div>
            <fieldset disabled>
              <p>Le texte de la scène, ses PNJ et les éléments à placer.</p>
              <label className="vg-field">
                Ce qui a changé
                <textarea className="vg-input" rows={3} placeholder="Morts, promesses, dégâts, fausses pistes" />
              </label>
              <div className="half">
                <label className="vg-field">
                  Ambiance
                  <select className="vg-input">
                    <option>Celle de la scène</option>
                  </select>
                </label>
                <label className="vg-field">
                  Carte
                  <select className="vg-input">
                    <option>Aucune</option>
                  </select>
                </label>
              </div>
            </fieldset>
            <button
              type="button"
              className="vg-button is-primary main-action"
              onClick={() => void send('ActivateScene', selected.id)}
            >
              {selected === current ? 'Relancer cette scène' : 'Jouer cette scène'}
            </button>
          </div>
        )}
      </div>
    </section>
  );
}
