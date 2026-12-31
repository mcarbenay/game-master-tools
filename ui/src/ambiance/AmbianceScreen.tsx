import { useState } from 'react';
import { Icon } from './Icon';
import { PlayScreen } from './PlayScreen';
import { SceneEditor, sceneFromCurrentSound } from './SceneEditor';
import { SoundPanel, categories } from './SoundPanel';
import { Transport } from './Transport';
import { matches } from './search';
import type { InstalledCampaign } from '../table/types';
import type { AppState, Category, Scene } from './types';
import type { Remote } from './useRemote';
import { UpdatePanel } from '../updates/UpdatePanel';
import { RoomPanel } from '../people/RoomPanel';
import type { RoomState } from '../people/types';
import type { Updates } from '../updates/useUpdates';

const DEFAULT_OUTPUT = '';

interface Props {
  remote: Remote;
  state: AppState;
  /** The campaign being played, or null with the sounds of the table alone. */
  campaign: InstalledCampaign | null;
  updates: Updates;
  room: RoomState;
}

export function AmbianceScreen({ remote, state, campaign, updates, room }: Props) {
  const { receivedAt, sounds, scenes, connected, error, send } = remote;
  const [view, setView] = useState<'play' | 'sounds'>('play');
  const [scene, setScene] = useState<Scene | null>(null);
  const [tab, setTab] = useState<Category>('music');
  const [search, setSearch] = useState('');
  const [editing, setEditing] = useState(false);
  const [leaving, setLeaving] = useState(false);
  const [sharing, setSharing] = useState(false);

  const visible = sounds.filter((s) => matches(s, search));
  const scenarios = [...new Set(scenes.flatMap((s) => s.scenario ?? []))];
  const { output } = state;
  const missing = output.selected !== null && !output.available.includes(output.selected);

  return (
    <div className="app">
      {!scene && (
        <header className="top">
          <img className="emblem" src="/embleme.svg" alt="" />
          <h1>{campaign?.name ?? 'Ambiance'}</h1>
          <nav className="views" aria-label="Écrans">
            <button type="button" aria-pressed={view === 'play'} onClick={() => setView('play')}>
              Jouer
            </button>
            <button type="button" aria-pressed={view === 'sounds'} onClick={() => setView('sounds')}>
              Sons
            </button>
          </nav>
          <button
            type="button"
            className="icon"
            aria-label="Écran partagé et joueurs"
            aria-pressed={sharing}
            onClick={() => setSharing(!sharing)}
          >
            <Icon name="screen" />
          </button>
          <button
            type="button"
            className="icon"
            aria-label={updates.status?.available ? 'Réglages, mise à jour disponible' : 'Réglages'}
            data-badge={Boolean(updates.status?.available)}
            aria-pressed={editing}
            onClick={() => setEditing(!editing)}
          >
            <Icon name="settings" />
          </button>
        </header>
      )}

      {sharing && !scene && (
        <div className="sharing vg">
          <RoomPanel room={room} remote={remote} />
        </div>
      )}

      {editing && !scene && (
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
          {leaving ? (
            <>
              <button type="button" className="danger" onClick={() => void send('CloseGame')}>
                Couper le son et revenir à l'accueil
              </button>
              <button type="button" className="quiet" onClick={() => setLeaving(false)}>
                Annuler
              </button>
            </>
          ) : (
            <button type="button" onClick={() => setLeaving(true)}>
              Quitter la partie
            </button>
          )}
          <UpdatePanel {...updates} />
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

      {scene ? (
        <SceneEditor
          key={scene.id}
          initial={scene}
          scenarios={campaign ? null : scenarios}
          sounds={sounds}
          send={send}
          onClose={() => setScene(null)}
        />
      ) : view === 'play' ? (
        <PlayScreen
          state={state}
          scenes={scenes}
          sounds={sounds}
          editing={editing}
          inCampaign={campaign !== null}
          send={send}
          onEdit={(edited, scenario) => setScene(edited ?? sceneFromCurrentSound(state, sounds, scenario))}
        />
      ) : (
        <>
          <input
            type="search"
            className="library-search"
            placeholder="Rechercher un son"
            aria-label="Rechercher un son"
            value={search}
            onChange={(event) => setSearch(event.target.value)}
          />
          <nav className="tabs" aria-label="Catégories">
            {categories.map((c) => (
              <button
                key={c.id}
                type="button"
                className={c.id}
                aria-pressed={tab === c.id}
                onClick={() => setTab(c.id)}
              >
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
                filtered={search.trim() !== ''}
                state={state}
                editing={editing}
                shown={tab === c.id}
                send={send}
              />
            ))}
          </main>
        </>
      )}

      {!scene && <Transport state={state} receivedAt={receivedAt} sounds={sounds} send={send} />}
    </div>
  );
}
