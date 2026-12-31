import { useState } from 'react';
import { Icon } from './Icon';
import { SoundPanel, categories } from './SoundPanel';
import { Transport } from './Transport';
import type { Category } from './types';
import { useRemote } from './useRemote';

const DEFAULT_OUTPUT = '';

const simplify = (text: string) =>
  text
    .normalize('NFD')
    .replace(/\p{Diacritic}/gu, '')
    .toLowerCase();

export function AmbianceScreen() {
  const { state, receivedAt, sounds, connected, error, send } = useRemote();
  const [tab, setTab] = useState<Category>('music');
  const [search, setSearch] = useState('');
  const [editing, setEditing] = useState(false);

  if (!state) return <p className="waiting">Connexion au serveur…</p>;

  const wanted = simplify(search.trim());
  const visible = wanted ? sounds.filter((s) => simplify(`${s.name} ${s.group ?? ''}`).includes(wanted)) : sounds;
  const { output } = state;
  const missing = output.selected !== null && !output.available.includes(output.selected);

  return (
    <div className="app">
      <header className="top">
        <h1>Ambiance</h1>
        <input
          type="search"
          placeholder="Rechercher un son"
          aria-label="Rechercher un son"
          value={search}
          onChange={(event) => setSearch(event.target.value)}
        />
        <button
          type="button"
          className="icon"
          aria-label="Réglages"
          aria-pressed={editing}
          onClick={() => setEditing(!editing)}
        >
          <Icon name="settings" />
        </button>
      </header>

      {editing && (
        <div className="settings">
          <label>
            Sortie audio
            <select
              value={output.selected ?? DEFAULT_OUTPUT}
              onChange={(event) => void send('SelectOutput', event.target.value || null)}
            >
              <option value={DEFAULT_OUTPUT}>Celle du système</option>
              {missing && <option value={output.selected!}>{output.selected} (débranchée)</option>}
              {output.available.map((name) => (
                <option key={name} value={name}>
                  {name}
                </option>
              ))}
            </select>
          </label>
          <button type="button" onClick={() => void send('Rescan')}>
            Relire les dossiers
          </button>
        </div>
      )}

      <div role="status" className="notices">
        {!connected && <p className="notice">Connexion perdue. Nouvelle tentative en cours…</p>}
        {connected && !output.active && <p className="notice">Aucune sortie audio ne répond.</p>}
        {connected && output.active && missing && (
          <p className="notice">
            {output.selected} est débranchée. Le son sort par {output.active}.
          </p>
        )}
        {error && <p className="notice">{error}</p>}
      </div>

      <nav className="tabs" aria-label="Catégories">
        {categories.map((c) => (
          <button key={c.id} type="button" className={c.id} aria-pressed={tab === c.id} onClick={() => setTab(c.id)}>
            {c.title}
          </button>
        ))}
      </nav>

      <main className="panels">
        {categories.map((c) => (
          <SoundPanel
            key={c.id}
            category={c}
            sounds={visible.filter((s) => s.category === c.id)}
            filtered={wanted !== ''}
            state={state}
            editing={editing}
            shown={tab === c.id}
            send={send}
          />
        ))}
      </main>

      <Transport state={state} receivedAt={receivedAt} sounds={sounds} send={send} />
    </div>
  );
}
