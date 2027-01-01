import type { ReactNode } from 'react';
import { Icon } from './Icon';
import { Slider } from './Slider';
import type { AppState, Category, Sound } from './types';
import type { Send } from './useRemote';
import { t } from '../i18n';

export const categories: { id: Category; title: string; bus: 'music' | 'ambience' | 'effects'; folder: string }[] = [
  { id: 'music', title: t`Musiques`, bus: 'music', folder: 'musiques' },
  { id: 'ambience', title: t`Sons de fond`, bus: 'ambience', folder: 'ambiances' },
  { id: 'effect', title: t`Effets`, bus: 'effects', folder: 'effets' },
];

/** Effects are the longest list: their groups stay folded until needed. */
function SoundGroup({ name, folded, children }: { name: string; folded: boolean; children: ReactNode }) {
  if (!name) return <div className="group">{children}</div>;
  if (!folded)
    return (
      <div className="group">
        <h3>{name}</h3>
        {children}
      </div>
    );
  return (
    <details className="group">
      <summary>{name}</summary>
      {children}
    </details>
  );
}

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
          label={t`Volume : ${category.title}`}
          value={state.volumes[category.bus]}
          onChange={(value) => void send('SetVolume', category.bus, value)}
        />
      </header>
      <div className="panel-body">
        {sounds.length === 0 && (
          <p className="empty">
            {filtered ? (
              t`Aucun son ne correspond à la recherche.`
            ) : (
              <>
                {t`Copie des fichiers dans`} <code>sons/{category.folder}</code>{t` : ils apparaîtront ici.`}
              </>
            )}
          </p>
        )}
        {[...groups].map(([group, items]) => (
          <SoundGroup key={group} name={group} folded={category.id === 'effect' && !filtered}>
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
                      {sound.variants > 1 && <span className="count"> {t`(${sound.variants} variantes)`}</span>}
                    </button>
                    {showVolume && (
                      <Slider
                        label={t`Volume : ${sound.name}`}
                        value={sound.volume}
                        onChange={(value) => void send('SetSoundVolume', sound.id, value)}
                      />
                    )}
                    {editing && category.id === 'effect' && (
                      <button
                        type="button"
                        className="favorite"
                        aria-pressed={sound.favorite}
                        aria-label={t`Favori : ${sound.name}`}
                        onClick={() => void send('SetFavorite', sound.id, !sound.favorite)}
                      >
                        <Icon name="star" />
                        {t`Favori`}
                      </button>
                    )}
                    {editing && (
                      <select
                        aria-label={t`Catégorie : ${sound.name}`}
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
          </SoundGroup>
        ))}
      </div>
    </section>
  );
}
