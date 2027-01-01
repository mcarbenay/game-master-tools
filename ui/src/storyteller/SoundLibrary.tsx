import { useState } from 'react';
import { matches } from '../ambiance/search';
import { categories, SoundPanel } from '../ambiance/SoundPanel';
import type { AppState, Category, Sound } from '../ambiance/types';
import type { Send } from '../ambiance/useRemote';
import { t } from '../i18n';

interface Props {
  state: AppState;
  sounds: Sound[];
  editing: boolean;
  onEditing: (editing: boolean) => void;
  onClose: () => void;
  send: Send;
}

/** Every sound of the table, for what no scene had planned. */
export function SoundLibrary({ state, sounds, editing, onEditing, onClose, send }: Props) {
  const [tab, setTab] = useState<Category>('music');
  const [search, setSearch] = useState('');
  const visible = sounds.filter((s) => matches(s, search));

  return (
    <section className="library" aria-label={t`Tous les sons`}>
      <div className="library-head">
        <button type="button" className="vg-button" onClick={onClose}>
          {t`Revenir aux effets`}
        </button>
        <input
          type="search"
          className="vg-input"
          placeholder={t`Rechercher un son`}
          aria-label={t`Rechercher un son`}
          value={search}
          onChange={(event) => setSearch(event.target.value)}
        />
        <button type="button" className="vg-link" aria-pressed={editing} onClick={() => onEditing(!editing)}>
          {editing ? t`Terminer` : t`Modifier`}
        </button>
      </div>
      <nav className="tabs" aria-label={t`Catégories`}>
        {categories.map((c) => (
          <button key={c.id} type="button" className={c.id} aria-pressed={tab === c.id} onClick={() => setTab(c.id)}>
            {c.title}
          </button>
        ))}
      </nav>
      <div className="panels">
        {categories.map((c) => (
          <SoundPanel
            key={c.id}
            category={c}
            sounds={visible.filter((s) => s.category === c.id)}
            filtered={search.trim() !== ''}
            state={state}
            editing={editing}
            shown={tab === c.id}
            send={send}
          />
        ))}
      </div>
    </section>
  );
}
