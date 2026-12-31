import { useEffect, useRef, useState } from 'react';
import { Link, useLocation, useSearchParams } from 'wouter';
import { fileAddress, type Ambiance, type Media, type MediaKind, type Scene } from './api';
import { soundsOf } from './ambianceSounds';
import { useStore, type DocumentStore, type Entry } from './documentStore';
import { SaveProblem, useAttempt } from './feedback';
import { SceneLinks } from './SceneLinks';
import type { CampaignMedias } from './useCampaignMedias';

interface Props {
  root: string;
  store: DocumentStore<Ambiance>;
  medias: CampaignMedias;
  scenes: Scene[];
}

export function AmbianceView({ root, store, medias, scenes }: Props) {
  const { entries } = useStore(store);
  const [search] = useSearchParams();
  const [, navigate] = useLocation();
  const [justCreated, setJustCreated] = useState('');
  const [failed, attempt] = useAttempt();

  const addressOf = (id: string) => `${root}/ambiances?ambiance=${id}`;
  const sorted = [...entries].sort((a, b) => a.document.name.localeCompare(b.document.name, 'fr', { numeric: true }));
  const opened = entries.find((entry) => entry.document.id === search.get('ambiance'));
  const first = sorted[0]?.document.id;
  // The address always names the open ambiance: renaming it may move it in the list.
  useEffect(() => {
    if (!opened && first) navigate(addressOf(first), { replace: true });
  });

  const create = () =>
    attempt(async () => {
      const ambiance = await store.create({ name: 'Nouvelle ambiance' });
      setJustCreated(ambiance.id);
      navigate(addressOf(ambiance.id));
    });

  return (
    <main className="columns">
      <section className="list" aria-label="Ambiances">
        <div className="row spread">
          <h1>Ambiances</h1>
          <button onClick={create}>Nouvelle</button>
        </div>
        {failed && <p role="alert">Le serveur ne répond pas. Réessaie.</p>}
        {sorted.length === 0 && (
          <p className="quiet">Une ambiance réunit une musique, des fonds sonores, des effets et une lumière.</p>
        )}
        <ul>
          {sorted.map(({ document }) => (
            <li key={document.id}>
              <Link href={addressOf(document.id)} aria-current={document === opened?.document ? 'true' : undefined}>
                <strong>{document.name.trim() || 'Sans nom'}</strong>
                <span className="quiet">
                  {document.light && <span className="swatch" style={{ background: document.light.color }} />}
                  {describe(document)}
                </span>
              </Link>
            </li>
          ))}
        </ul>
      </section>
      {opened && (
        <AmbianceSheet
          key={`${opened.document.id}:${opened.epoch}`}
          entry={opened}
          store={store}
          medias={medias.entries.map((entry) => entry.document)}
          scenes={scenes.filter((scene) => scene.ambianceId === opened.document.id)}
          root={root}
          isNew={opened.document.id === justCreated}
        />
      )}
    </main>
  );
}

function describe(ambiance: Ambiance) {
  const count = soundsOf(ambiance).size;
  const sounds = count === 0 ? 'Aucun son' : `${count} son${count > 1 ? 's' : ''}`;
  return ambiance.general ? `${sounds}, générale` : sounds;
}

interface SheetProps {
  entry: Entry<Ambiance>;
  store: DocumentStore<Ambiance>;
  medias: Media[];
  /** The scenes that use this ambiance. */
  scenes: Scene[];
  root: string;
  isNew: boolean;
}

function AmbianceSheet({ entry, store, medias, scenes, root, isNew }: SheetProps) {
  const { document } = entry;
  const { music, backgrounds, effectIds, light } = document;
  const [failed, attempt] = useAttempt();
  const nameField = useRef<HTMLInputElement>(null);
  const edit = (changes: Partial<Ambiance>) => store.edit(document.id, changes);

  useEffect(() => {
    if (isNew) nameField.current?.select();
  }, [isNew]);

  const ofKind = (kind: MediaKind) =>
    medias.filter((media) => media.kind === kind).sort((a, b) => a.name.localeCompare(b.name, 'fr', { numeric: true }));
  const nameOf = (id: string) => {
    const media = medias.find((other) => other.id === id);
    if (!media) return 'Son retiré de la campagne';
    return media.path ? media.name : `${media.name} (fichier absent)`;
  };
  const musics = ofKind('musique');
  const unusedBackgrounds = ofKind('fond').filter((media) => !backgrounds.some((sound) => sound.mediaId === media.id));
  // An effect stays visible here even if its type was changed afterwards.
  const effects = [...new Set([...ofKind('effet').map((media) => media.id), ...effectIds])];
  const none = (what: string) => (
    <span className="quiet">
      Aucun {what} dans la campagne.{' '}
      <Link href={`${root}/medias`} className="text-link">
        En ajouter
      </Link>
    </span>
  );

  return (
    <section className="sheet" aria-label="Ambiance ouverte">
      <SaveProblem store={store} entry={entry} />
      <label>
        Nom
        <input
          ref={nameField}
          value={document.name}
          maxLength={200}
          onChange={(event) => edit({ name: event.target.value })}
        />
      </label>

      <fieldset>
        <legend>Musique</legend>
        <select
          aria-label="Musique"
          value={music.mode === 'jouer' ? (music.mediaId ?? '') : music.mode}
          onChange={({ target: { value } }) =>
            edit({
              music:
                value === 'garder' || value === 'silence'
                  ? { ...music, mode: value, mediaId: null }
                  : { ...music, mode: 'jouer', mediaId: value },
            })
          }
        >
          <option value="garder">Garder la musique en cours</option>
          <option value="silence">Silence</option>
          {music.mediaId && !musics.some((media) => media.id === music.mediaId) && (
            <option value={music.mediaId}>{nameOf(music.mediaId)}</option>
          )}
          {musics.map((media) => (
            <option key={media.id} value={media.id}>
              {nameOf(media.id)}
            </option>
          ))}
        </select>
        {music.mode === 'jouer' && music.mediaId && (
          <SoundRow
            name={nameOf(music.mediaId)}
            hideName
            mediaId={music.mediaId}
            volume={music.volume}
            onVolume={(volume) => edit({ music: { ...music, volume } })}
          />
        )}
        {musics.length === 0 && none('morceau')}
      </fieldset>

      <fieldset>
        <legend>Fonds sonores, en boucle</legend>
        {backgrounds.map((sound) => (
          <SoundRow
            key={sound.mediaId}
            name={nameOf(sound.mediaId)}
            mediaId={sound.mediaId}
            volume={sound.volume}
            onVolume={(volume) =>
              edit({ backgrounds: backgrounds.map((other) => (other === sound ? { ...sound, volume } : other)) })
            }
            onRemove={() => edit({ backgrounds: backgrounds.filter((other) => other !== sound) })}
          />
        ))}
        {unusedBackgrounds.length > 0 && (
          <select
            aria-label="Ajouter un fond sonore"
            value=""
            onChange={(event) => edit({ backgrounds: [...backgrounds, { mediaId: event.target.value, volume: 50 }] })}
          >
            <option value="">Ajouter un fond sonore…</option>
            {unusedBackgrounds.map((media) => (
              <option key={media.id} value={media.id}>
                {nameOf(media.id)}
              </option>
            ))}
          </select>
        )}
        {unusedBackgrounds.length === 0 && backgrounds.length === 0 && none('fond sonore')}
      </fieldset>

      <fieldset>
        <legend>Effets à portée de main</legend>
        <div className="toolbar">
          {effects.map((id) => {
            const on = effectIds.includes(id);
            return (
              <button
                key={id}
                aria-pressed={on}
                onClick={() => edit({ effectIds: on ? effectIds.filter((other) => other !== id) : [...effectIds, id] })}
              >
                {nameOf(id)}
              </button>
            );
          })}
        </div>
        {effects.length === 0 && none('effet')}
      </fieldset>

      <fieldset>
        <legend>Lumière</legend>
        <label className="check">
          <input
            type="checkbox"
            checked={light !== null}
            onChange={(event) => edit({ light: event.target.checked ? { color: '#ffb35c', power: 60 } : null })}
          />
          Changer la lumière
        </label>
        {light && (
          <div className="row light">
            <label>
              Couleur
              <input
                type="color"
                value={light.color}
                onChange={(event) => edit({ light: { ...light, color: event.target.value } })}
              />
            </label>
            <label className="grow">
              Puissance : {light.power} %
              <input
                type="range"
                min={0}
                max={100}
                value={light.power}
                onChange={(event) => edit({ light: { ...light, power: event.target.valueAsNumber } })}
              />
            </label>
          </div>
        )}
        <p className="quiet">
          Tu choisis une couleur, pas des lampes : chaque table l’envoie aux siennes, donc l’ambiance marche aussi chez les autres.
        </p>
      </fieldset>

      <label className="check">
        <input
          type="checkbox"
          checked={document.general}
          onChange={(event) => edit({ general: event.target.checked })}
        />
        Ambiance générale, proposée au conteur dans toutes les scènes
      </label>
      <SceneLinks scenes={scenes} root={root} />
      <button className="danger start" onClick={() => attempt(() => store.remove(document.id))}>
        Supprimer l’ambiance
      </button>
      {failed && <p role="alert">Le serveur ne répond pas. L’ambiance est toujours là.</p>}
    </section>
  );
}

interface SoundRowProps {
  name: string;
  hideName?: boolean;
  mediaId: string;
  volume: number;
  onVolume: (volume: number) => void;
  onRemove?: () => void;
}

/** The player follows the volume chosen for the table, to judge the balance between sounds. */
function SoundRow({ name, hideName, mediaId, volume, onVolume, onRemove }: SoundRowProps) {
  const player = useRef<HTMLAudioElement>(null);
  useEffect(() => {
    if (player.current) player.current.volume = volume / 100;
  }, [volume, mediaId]);

  return (
    <div className="sound">
      {!hideName && <strong>{name}</strong>}
      <audio key={mediaId} ref={player} src={fileAddress(mediaId)} controls controlsList="nodownload noplaybackrate" loop preload="none" />
      <label>
        Volume : {volume} %
        <input
          type="range"
          aria-label={`Volume de ${name}`}
          min={0}
          max={100}
          value={volume}
          onChange={(event) => onVolume(event.target.valueAsNumber)}
        />
      </label>
      {onRemove && (
        <button onClick={onRemove} aria-label={`Retirer ${name}`}>
          Retirer
        </button>
      )}
    </div>
  );
}
