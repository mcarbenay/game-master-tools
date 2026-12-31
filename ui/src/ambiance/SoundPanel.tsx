import { Slider } from './Slider';
import type { AppState, Category, Sound } from './types';
import type { Send } from './useRemote';

export const categories: { id: Category; title: string; bus: 'music' | 'ambience' | 'effects'; folder: string }[] = [
  { id: 'music', title: 'Musiques', bus: 'music', folder: 'musiques' },
  { id: 'ambience', title: 'Sons de fond', bus: 'ambience', folder: 'ambiances' },
  { id: 'effect', title: 'Effets', bus: 'effects', folder: 'effets' },
];

interface Props {
  category: (typeof categories)[number];
  sounds: Sound[];
  filtered: boolean;
  state: AppState;
  editing: boolean;
  shown: boolean;
  send: Send;
}

export function SoundPanel({ category, sounds, filtered, state, editing, shown, send }: Props) {
  const isPlaying = (sound: Sound) =>
    category.id === 'music'
      ? state.music?.soundId === sound.id
      : category.id === 'ambience'
        ? state.ambiences.includes(sound.id)
        : state.effects.includes(sound.id);

  const trigger = (sound: Sound) => {
    if (category.id === 'music') {
      if (isPlaying(sound)) void send('PauseMusic', !state.music?.paused);
      else void send('PlayMusic', sound.id);
    } else if (category.id === 'ambience') void send('SetAmbience', sound.id, !isPlaying(sound));
    else void send('PlayEffect', sound.id);
  };

  // Map.groupBy is missing from the older tablets this may run on.
  const groups = new Map<string, Sound[]>();
  for (const sound of sounds) {
    const group = sound.group ?? '';
    groups.set(group, [...(groups.get(group) ?? []), sound]);
  }

  return (
    <section className={`panel ${category.id}`} data-shown={shown} aria-label={category.title}>
      <header className="panel-head">
        <h2>{category.title}</h2>
        <Slider
          label={`Volume : ${category.title}`}
          value={state.volumes[category.bus]}
          onChange={(value) => void send('SetVolume', category.bus, value)}
        />
      </header>
      <div className="panel-body">
        {sounds.length === 0 && (
          <p className="empty">
            {filtered ? (
              'Aucun son ne correspond à la recherche.'
            ) : (
              <>
                Copie des fichiers dans <code>sons/{category.folder}</code> : ils apparaîtront ici.
              </>
            )}
          </p>
        )}
        {[...groups].map(([group, items]) => (
          <div key={group} className="group">
            {group && <h3>{group}</h3>}
            <ul className="sounds">
              {items.map((sound) => {
                const playing = isPlaying(sound);
                const showVolume = editing || (playing && category.id === 'ambience');
                return (
                  <li key={sound.id} className="sound" data-playing={playing}>
                    <button
                      type="button"
                      aria-pressed={category.id === 'effect' ? undefined : playing}
                      onClick={() => trigger(sound)}
                    >
                      {sound.name}
                    </button>
                    {showVolume && (
                      <Slider
                        label={`Volume : ${sound.name}`}
                        value={sound.volume}
                        onChange={(value) => void send('SetSoundVolume', sound.id, value)}
                      />
                    )}
                    {editing && (
                      <select
                        aria-label={`Catégorie : ${sound.name}`}
                        value={sound.category}
                        onChange={(event) => void send('SetCategory', sound.id, event.target.value)}
                      >
                        {categories.map((c) => (
                          <option key={c.id} value={c.id}>
                            {c.title}
                          </option>
                        ))}
                      </select>
                    )}
                  </li>
                );
              })}
            </ul>
          </div>
        ))}
      </div>
    </section>
  );
}
