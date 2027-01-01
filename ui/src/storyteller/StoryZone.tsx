import { useState } from 'react';
import type { Scene } from '../ambiance/types';
import type { Send } from '../ambiance/useRemote';
import { NoteForm } from '../teams/NoteForm';
import type { MapsState } from '../table/types';
import { EntryChips } from './EntryChips';
import { Markdown } from './Markdown';
import { ScenarioPicker } from './ScenarioPicker';
import { linesOf, type CampaignTextsView } from './useCampaignTexts';
import type { Story } from './useStory';
import { t } from '../i18n';

interface Props {
  story: Story;
  texts: CampaignTextsView;
  maps: MapsState['maps'];
  onEntry: (id: string) => void;
  send: Send;
  /** The scenes that the team has already played. */
  played: string[];
  canNote: boolean;
}

export function StoryZone({ story, texts, maps, onEntry, send, played, canNote }: Props) {
  const [selectedId, setSelectedId] = useState<string | null>(null);
  const { current, scenes, generic, scenario } = story;
  const selected = scenes.find((s) => s.id === selectedId) ?? scenes.find((s) => s === current) ?? scenes[0];
  const written = texts.content?.scenes.find((s) => s.id === selected?.id);
  const stateOf = (scene: Scene) => {
    if (scene === current) return t`En cours`;
    const rank = scenes.indexOf(scene) + 1;
    return played.includes(scene.id) ? t`Scène ${rank}, déjà jouée` : t`Scène ${rank}`;
  };

  return (
    <section className="zone-body" aria-labelledby="zone-title">
      <div className="zone-head">
        <h2 id="zone-title">{scenario ?? t`Scénario`}</h2>
        <ScenarioPicker story={story} />
        <div className="vg-segments" role="group" aria-label={t`Forme du scénario`}>
          <button type="button" className="vg-button" aria-pressed="true">
            {t`Fil`}
          </button>
          <button type="button" className="vg-button" disabled>
            {t`Plan`}
          </button>
        </div>
      </div>
      <div className="zone-columns">
        <div className="stack">
          {scenes.length === 0 && <p className="vg-quiet">{t`Aucune scène dans ce scénario.`}</p>}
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
              <h3 className="label">{t`Étapes génériques, à lancer à tout moment`}</h3>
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
              {t`Ça part en vrille ?`}
            </label>
            <div className="input-row">
              <input id="derail" className="vg-input" placeholder={t`Que font-ils à la place ?`} />
              <button type="button" className="vg-button">
                {t`Improviser`}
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
            {texts.problem && <p className="notice">{texts.problem}</p>}
            {written && (
              <>
                {written.text.trim() ? (
                  <Markdown text={written.text} lore={texts.lore} onEntry={onEntry} />
                ) : (
                  <p className="vg-quiet">{t`Rien d’écrit pour cette scène.`}</p>
                )}
                {written.reminders.trim() && (
                  <div className="stack-tight">
                    <h4 className="label">{t`À ne pas oublier`}</h4>
                    <ul className="plain-list">
                      {linesOf(written.reminders).map((line, index) => (
                        <li key={index}>{line}</li>
                      ))}
                    </ul>
                  </div>
                )}
                <EntryChips entries={texts.entriesOf(written)} onEntry={onEntry} />
              </>
            )}
            {canNote && (
              <div className="stack-tight">
                <h4 className="label">{t`Ce qui a changé`}</h4>
                <NoteForm
                  withSecret
                  placeholder={t`Morts, promesses, dégâts, fausses pistes`}
                  onSave={(text, secret) => send('WriteNote', text, secret)}
                />
              </div>
            )}
            <fieldset disabled>
              <div className="half">
                <label className="vg-field">
                  {t`Ambiance`}
                  <select className="vg-input">
                    <option>{t`Celle de la scène`}</option>
                  </select>
                </label>
                <label className="vg-field">
                  {t`Carte`}
                  <select className="vg-input">
                    <option>{maps.find((map) => map.id === written?.mapId)?.name ?? t`Aucune`}</option>
                  </select>
                </label>
              </div>
            </fieldset>
            <button
              type="button"
              className="vg-button is-primary main-action"
              onClick={() => void send('ActivateScene', selected.id)}
            >
              {selected === current ? t`Relancer cette scène` : t`Jouer cette scène`}
            </button>
          </div>
        )}
      </div>
    </section>
  );
}
