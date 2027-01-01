import { useEffect, useRef, useState } from 'react';
import { Link, useLocation, useSearchParams } from 'wouter';
import { fileAddress, type Ambiance, type LightMovement, type Media, type MediaKind, type Scene } from './api';
import { soundsOf } from './ambianceSounds';
import { useStore, type DocumentStore, type Entry } from './documentStore';
import { SaveProblem, useAttempt } from './feedback';
import { SceneLinks } from './SceneLinks';
import type { CampaignMedias } from './useCampaignMedias';
import { locale, plural, t } from './i18n';

const movements: Record<LightMovement, string> = {
  fixe: t`Fixe`,
  bougie: t`Bougie`,
  flammes: t`Flammes`,
  orage: t`Orage`,
  respiration: t`Respiration`,
  eau: t`Eau`,
};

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
  const sorted = [...entries].sort((a, b) => a.document.name.localeCompare(b.document.name, locale, { numeric: true }));
  const opened = entries.find((entry) => entry.document.id === search.get('ambiance'));
  const first = sorted[0]?.document.id;
  // The address always names the open ambiance: renaming it may move it in the list.
  useEffect(() => {
    if (!opened && first) navigate(addressOf(first), { replace: true });
  });

  const create = () =>
    attempt(async () => {
      const ambiance = await store.create({ name: t`Nouvelle ambiance` });
      setJustCreated(ambiance.id);
      navigate(addressOf(ambiance.id));
    });

  return (
    <main className="columns">
      <section className="list" aria-label={t`Ambiances`}>
        <div className="row spread">
          <h1>{t`Ambiances`}</h1>
          <button onClick={create}>{t`Nouvelle`}</button>
        </div>
        {failed && <p role="alert">{t`Le serveur ne répond pas. Réessaie.`}</p>}
        {sorted.length === 0 && (
          <p className="quiet">{t`Une ambiance réunit une musique, des fonds sonores, des effets et une lumière.`}</p>
        )}
        <ul>
          {sorted.map(({ document }) => (
            <li key={document.id}>
              <Link href={addressOf(document.id)} aria-current={document === opened?.document ? 'true' : undefined}>
                <strong>{document.name.trim() || t`Sans nom`}</strong>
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
  const sounds = count === 0 ? t`Aucun son` : plural(count, t`${count} son`, t`${count} sons`);
  return ambiance.general ? t`${sounds}, générale` : sounds;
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
    medias.filter((media) => media.kind === kind).sort((a, b) => a.name.localeCompare(b.name, locale, { numeric: true }));
  const nameOf = (id: string) => {
    const media = medias.find((other) => other.id === id);
    if (!media) return t`Son retiré de la campagne`;
    return media.path ? media.name : t`${media.name} (fichier absent)`;
  };
  const musics = ofKind('musique');
  const unusedBackgrounds = ofKind('fond').filter((media) => !backgrounds.some((sound) => sound.mediaId === media.id));
  // An effect stays visible here even if its type was changed afterwards.
  const effects = [...new Set([...ofKind('effet').map((media) => media.id), ...effectIds])];
  const none = (reason: string) => (
    <span className="quiet">
      {reason}{' '}
      <Link href={`${root}/media`} className="text-link">
        {t`En ajouter`}
      </Link>
    </span>
  );

  return (
    <section className="sheet" aria-label={t`Ambiance ouverte`}>
      <SaveProblem store={store} entry={entry} />
      <label>
        {t`Nom`}
        <input
          ref={nameField}
          value={document.name}
          maxLength={200}
          onChange={(event) => edit({ name: event.target.value })}
        />
      </label>

      <fieldset>
        <legend>{t`Musique`}</legend>
        <select
          aria-label={t`Musique`}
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
          <option value="garder">{t`Garder la musique en cours`}</option>
          <option value="silence">{t`Silence`}</option>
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
        {musics.length === 0 && none(t`Aucun morceau dans la campagne.`)}
      </fieldset>

      <fieldset>
        <legend>{t`Fonds sonores, en boucle`}</legend>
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
            aria-label={t`Ajouter un fond sonore`}
            value=""
            onChange={(event) => edit({ backgrounds: [...backgrounds, { mediaId: event.target.value, volume: 50 }] })}
          >
            <option value="">{t`Ajouter un fond sonore…`}</option>
            {unusedBackgrounds.map((media) => (
              <option key={media.id} value={media.id}>
                {nameOf(media.id)}
              </option>
            ))}
          </select>
        )}
        {unusedBackgrounds.length === 0 && backgrounds.length === 0 && none(t`Aucun fond sonore dans la campagne.`)}
      </fieldset>

      <fieldset>
        <legend>{t`Effets à portée de main`}</legend>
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
        {effects.length === 0 && none(t`Aucun effet dans la campagne.`)}
      </fieldset>

      <fieldset>
        <legend>{t`Lumière`}</legend>
        <label className="check">
          <input
            type="checkbox"
            checked={light !== null}
            onChange={(event) => edit({ light: event.target.checked ? { color: '#ffb35c', power: 60, movement: 'fixe' } : null })}
          />
          {t`Changer la lumière`}
        </label>
        {light && (
          <div className="row light">
            <label>
              {t`Couleur`}
              <input
                type="color"
                value={light.color}
                onChange={(event) => edit({ light: { ...light, color: event.target.value } })}
              />
            </label>
            <label>
              {t`Mouvement`}
              <select
                value={light.movement}
                onChange={(event) => edit({ light: { ...light, movement: event.target.value as LightMovement } })}
              >
                {Object.entries(movements).map(([id, label]) => (
                  <option key={id} value={id}>
                    {label}
                  </option>
                ))}
              </select>
            </label>
            <label className="grow">
              {t`Puissance : ${light.power} %`}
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
        {light?.movement === 'orage' && <p className="quiet">{t`La couleur est celle du ciel : les éclairs sont blancs.`}</p>}
        <p className="quiet">
          {t`Tu choisis une couleur, pas des lampes : chaque table l’envoie aux siennes, donc l’ambiance marche aussi chez les autres.`}
        </p>
      </fieldset>

      <label className="check">
        <input
          type="checkbox"
          checked={document.general}
          onChange={(event) => edit({ general: event.target.checked })}
        />
        {t`Ambiance générale, proposée au conteur dans toutes les scènes`}
      </label>
      <SceneLinks scenes={scenes} root={root} />
      <button className="danger start" onClick={() => attempt(() => store.remove(document.id))}>
        {t`Supprimer l’ambiance`}
      </button>
      {failed && <p role="alert">{t`Le serveur ne répond pas. L’ambiance est toujours là.`}</p>}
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
        {t`Volume : ${volume} %`}
        <input
          type="range"
          aria-label={t`Volume de ${name}`}
          min={0}
          max={100}
          value={volume}
          onChange={(event) => onVolume(event.target.valueAsNumber)}
        />
      </label>
      {onRemove && (
        <button onClick={onRemove} aria-label={t`Retirer ${name}`}>
          {t`Retirer`}
        </button>
      )}
    </div>
  );
}
