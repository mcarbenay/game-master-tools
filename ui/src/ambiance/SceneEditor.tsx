import { useState } from 'react';
import { Slider } from './Slider';
import { matches } from './search';
import type { AppState, Scene, Sound } from './types';
import type { Send } from './useRemote';
import { t } from '../i18n';

const KEEP = 'keep';
const SILENCE = 'silence';

/** A new scene starts from what is being heard. */
export function sceneFromCurrentSound(state: AppState, sounds: Sound[], scenario: string | null): Scene {
  const volume = (id: string) => sounds.find((s) => s.id === id)?.volume ?? 1;
  const music = state.music?.soundId ?? null;
  return {
    id: '',
    name: '',
    scenario,
    music: { mode: music ? 'play' : 'keep', soundId: music, volume: music ? volume(music) : 1 },
    ambiences: state.ambiences.map((id) => ({ soundId: id, volume: volume(id) })),
    effects: [],
    locked: false,
  };
}

interface Props {
  initial: Scene;
  /** null: during a campaign, a scene made here fits anywhere. */
  scenarios: string[] | null;
  sounds: Sound[];
  send: Send;
  onClose: () => void;
}

export function SceneEditor({ initial, scenarios, sounds, send, onClose }: Props) {
  const [scene, setScene] = useState(initial);
  const [confirming, setConfirming] = useState(false);
  const change = (part: Partial<Scene>) => setScene((before) => ({ ...before, ...part }));
  const { music } = scene;

  const save = async (event: React.FormEvent) => {
    event.preventDefault();
    if (await send('SaveScene', scene)) onClose();
  };

  const remove = async () => {
    if (!confirming) setConfirming(true);
    else if (await send('DeleteScene', scene.id)) onClose();
  };

  const pickMusic = (value: string) => {
    if (value === KEEP || value === SILENCE) change({ music: { mode: value, soundId: null, volume: 1 } });
    else change({ music: { mode: 'play', soundId: value, volume: sounds.find((s) => s.id === value)?.volume ?? 1 } });
  };

  const toggleAmbience = (sound: Sound) =>
    change({
      ambiences: scene.ambiences.some((a) => a.soundId === sound.id)
        ? scene.ambiences.filter((a) => a.soundId !== sound.id)
        : [...scene.ambiences, { soundId: sound.id, volume: sound.volume }],
    });

  const toggleEffect = (sound: Sound) =>
    change({
      effects: scene.effects.includes(sound.id)
        ? scene.effects.filter((id) => id !== sound.id)
        : [...scene.effects, sound.id],
    });

  return (
    <form className="editor" onSubmit={(event) => void save(event)}>
      <div className="editor-body">
        <section className="fields">
          <h2>{initial.id ? t`Modifier la scène` : t`Nouvelle scène`}</h2>
          <label>
            {t`Nom`}
            <input
              type="text"
              required
              maxLength={60}
              value={scene.name}
              autoFocus={!initial.id}
              onChange={(event) => change({ name: event.target.value })}
            />
          </label>
          {scenarios && (
            <label>
              {t`Scénario`}
              <input
                type="text"
                maxLength={60}
                list="scenarios"
                placeholder={t`Vide : ambiance générale`}
                value={scene.scenario ?? ''}
                onChange={(event) => change({ scenario: event.target.value || null })}
              />
              <datalist id="scenarios">
                {scenarios.map((name) => (
                  <option key={name} value={name} />
                ))}
              </datalist>
            </label>
          )}
          <label>
            {t`Musique`}
            <select
              value={music.mode === 'play' ? music.soundId! : music.mode}
              onChange={(e) => pickMusic(e.target.value)}
            >
              <option value={KEEP}>{t`Garder celle en cours`}</option>
              <option value={SILENCE}>{t`Aucune musique`}</option>
              {music.mode === 'play' && !sounds.some((s) => s.id === music.soundId && s.category === 'music') && (
                <option value={music.soundId!}>{t`Musique introuvable`}</option>
              )}
              {sounds
                .filter((s) => s.category === 'music')
                .map((s) => (
                  <option key={s.id} value={s.id}>
                    {s.group ? `${s.group} : ${s.name}` : s.name}
                  </option>
                ))}
            </select>
          </label>
          {music.mode === 'play' && (
            <div className="music">
              <Slider
                label={t`Volume de la musique`}
                value={music.volume}
                onChange={(volume) => change({ music: { ...music, volume } })}
              />
            </div>
          )}
        </section>
        <Picker
          title={t`Sons de fond`}
          kind="ambience"
          sounds={sounds}
          selected={scene.ambiences.map((a) => a.soundId)}
          onToggle={toggleAmbience}
          extra={(sound) => (
            <Slider
              label={t`Volume : ${sound.name}`}
              value={scene.ambiences.find((a) => a.soundId === sound.id)?.volume ?? 1}
              onChange={(volume) =>
                change({ ambiences: scene.ambiences.map((a) => (a.soundId === sound.id ? { ...a, volume } : a)) })
              }
            />
          )}
        />
        <Picker
          title={t`Effets à portée de main`}
          kind="effect"
          sounds={sounds}
          selected={scene.effects}
          onToggle={toggleEffect}
        />
      </div>
      <footer className="editor-actions">
        {initial.id && (
          <button type="button" className="danger" onClick={() => void remove()}>
            {confirming ? t`Confirmer la suppression` : t`Supprimer`}
          </button>
        )}
        <button type="button" onClick={onClose}>
          {t`Annuler`}
        </button>
        <button type="submit" className="primary">
          {t`Enregistrer la scène`}
        </button>
      </footer>
    </form>
  );
}

interface PickerProps {
  title: string;
  kind: 'ambience' | 'effect';
  sounds: Sound[];
  selected: string[];
  onToggle: (sound: Sound) => void;
  extra?: (sound: Sound) => React.ReactNode;
}

/** Chosen sounds first, then the rest of the library. */
function Picker({ title, kind, sounds, selected, onToggle, extra }: PickerProps) {
  const [search, setSearch] = useState('');
  const all = sounds.filter((s) => s.category === kind);
  const chosen = selected.flatMap((id) => all.find((s) => s.id === id) ?? []);
  const others = all.filter((s) => !selected.includes(s.id) && matches(s, search));

  return (
    <section className={`picker ${kind}`} aria-label={title}>
      <h2>
        {title} <span className="count">({chosen.length})</span>
      </h2>
      <ul>
        {chosen.map((sound) => (
          <li key={sound.id} className="picked">
            <label>
              <input type="checkbox" checked onChange={() => onToggle(sound)} />
              {sound.name}
            </label>
            {extra?.(sound)}
          </li>
        ))}
      </ul>
      <input
        type="search"
        placeholder={t`Chercher un son à ajouter`}
        aria-label={t`Chercher : ${title}`}
        value={search}
        onChange={(event) => setSearch(event.target.value)}
        onKeyDown={(event) => event.key === 'Enter' && event.preventDefault()}
      />
      <ul>
        {others.map((sound) => (
          <li key={sound.id}>
            <label>
              <input type="checkbox" checked={false} onChange={() => onToggle(sound)} />
              <span>
                {sound.name}
                {sound.group && <span className="count"> {sound.group}</span>}
              </span>
            </label>
          </li>
        ))}
      </ul>
    </section>
  );
}
