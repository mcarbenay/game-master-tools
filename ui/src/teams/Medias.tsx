import { useState } from 'react';
import { Icon } from '../ambiance/Icon';
import type { ShownPicture } from '../people/types';
import { t } from '../i18n';
import type { Media } from './types';

export interface MediaActions {
  add: (file: File) => Promise<unknown>;
  rename: (id: string, name: string) => void;
  remove: (id: string) => void;
  /** Only for a character. */
  choosePortrait?: (id: string) => void;
  /** Only for a character. False goes back to the portrait. */
  choosePawn?: (id: string, chosen: boolean) => void;
}

interface Props {
  medias: Media[];
  /** Whose they are, for those who hear the page. */
  owner: string;
  /** Left out during a game: preparing is done on another page. */
  edit?: MediaActions;
  /** Puts a picture on the common screen, or takes it away. */
  show?: { pictures: ShownPicture[]; toggle: (id: string, shown: boolean) => void; focus: (id: string | null) => void };
  /** Plays a sound on the speakers of the table, or stops it. Otherwise it is heard on this device. */
  play?: { id: string | null; toggle: (id: string, playing: boolean) => void };
}

const images = 'image/jpeg,image/png,image/webp,image/gif';
const sounds = 'audio/*,.m4a,.mp3,.wav,.ogg,.opus,.aac,.flac';

export const portraitOf = (medias: Media[]) => medias.find((media) => media.portrait)?.address;

/** The pictures and the sounds of a character or of the team, with what can be done to them. */
export function Medias({ medias, owner, edit, show, play }: Props) {
  const [openId, setOpenId] = useState<string | null>(null);
  const [sending, setSending] = useState(false);
  const [problem, setProblem] = useState('');

  const send = async (files: File[]) => {
    setSending(true);
    setProblem('');
    try {
      for (const file of files) await edit?.add(file);
    } catch (error) {
      setProblem(error instanceof Error ? error.message : '');
    }
    setSending(false);
  };

  return (
    <div className="medias">
      {medias.length > 0 && (
        <ul aria-label={t`Images et sons : ${owner}`}>
          {medias.map((media) => {
            const open = media.id === openId;
            const card = show?.pictures.find((picture) => picture.id === media.id);
            const shown = card !== undefined;
            const playing = play?.id === media.id;
            return (
              <li key={media.id}>
                <div className="media">
                  {media.kind === 'image' ? (
                    <a href={media.address} target="_blank" rel="noreferrer" aria-label={t`Voir ${media.name} en grand`}>
                      <img src={media.address} alt="" loading="lazy" />
                    </a>
                  ) : (
                    <button
                      type="button"
                      className="vg-button"
                      aria-label={playing ? t`Arrêter ${media.name}` : t`Écouter ${media.name}`}
                      onClick={() => (play ? play.toggle(media.id, playing) : listen(media.address))}
                    >
                      <Icon name={playing ? 'stop' : 'play'} />
                    </button>
                  )}
                  <span>
                    {media.name}
                    {media.seconds !== null && <span className="vg-quiet"> {t`${Math.max(1, Math.round(media.seconds))} s`}</span>}
                    {media.portrait && <span className="vg-quiet"> {t`(portrait)`}</span>}
                    {media.pawn && <span className="vg-quiet"> {t`(pion)`}</span>}
                  </span>
                  {show && card && (
                    <button type="button" className="vg-button" onClick={() => show.focus(card.focused ? null : media.id)}>
                      {card.focused ? t`Réduire` : t`Agrandir`}
                    </button>
                  )}
                  {show && media.kind === 'image' && (
                    <button type="button" className="vg-button" aria-pressed={shown} onClick={() => show.toggle(media.id, shown)}>
                      {shown ? t`Ne plus montrer` : t`Montrer`}
                    </button>
                  )}
                  {edit && (
                    <button
                      type="button"
                      className="vg-button"
                      aria-expanded={open}
                      aria-label={t`Modifier ${media.name}`}
                      onClick={() => setOpenId(open ? null : media.id)}
                    >
                      <Icon name="edit" />
                    </button>
                  )}
                </div>
                {edit && open && (
                  <MediaForm
                    media={media}
                    onRename={(name) => {
                      edit.rename(media.id, name);
                      setOpenId(null);
                    }}
                    onRemove={() => edit.remove(media.id)}
                    onPortrait={edit.choosePortrait && media.kind === 'image' && !media.portrait ? () => edit.choosePortrait!(media.id) : undefined}
                    onPawn={edit.choosePawn && media.kind === 'image' ? () => edit.choosePawn!(media.id, !media.pawn) : undefined}
                  />
                )}
              </li>
            );
          })}
        </ul>
      )}
      {edit && <MediaPickers sending={sending} onFiles={send} />}
      {problem && (
        <p className="notice" role="alert">
          {problem}
        </p>
      )}
    </div>
  );
}

function listen(address: string) {
  void new Audio(address).play().catch(() => {});
}

export function MediaPickers({ sending, onFiles }: { sending: boolean; onFiles: (files: File[]) => void }) {
  return (
    <>
      <div className="actions">
        <Picker label={t`Ajouter une image`} accept={images} disabled={sending} onFiles={onFiles} />
        <Picker label={t`Ajouter un son`} accept={sounds} disabled={sending} onFiles={onFiles} />
      </div>
      <p className="vg-quiet" role="status">
        {sending ? t`Envoi en cours…` : t`Un son dure 10 secondes au plus. Le dictaphone du téléphone convient très bien.`}
      </p>
    </>
  );
}

interface PickerProps {
  label: string;
  accept: string;
  disabled: boolean;
  onFiles: (files: File[]) => void;
}

function Picker({ label, accept, disabled, onFiles }: PickerProps) {
  return (
    <label className="vg-button file-picker" aria-disabled={disabled}>
      <Icon name="add" />
      {label}
      <input
        type="file"
        accept={accept}
        multiple
        disabled={disabled}
        onChange={(event) => {
          onFiles([...(event.target.files ?? [])]);
          // The same file may be chosen again.
          event.target.value = '';
        }}
      />
    </label>
  );
}

interface FormProps {
  media: Media;
  onRename: (name: string) => void;
  onRemove: () => void;
  onPortrait?: () => void;
  onPawn?: () => void;
}

function MediaForm({ media, onRename, onRemove, onPortrait, onPawn }: FormProps) {
  const [name, setName] = useState(media.name);
  const [sure, setSure] = useState(false);
  return (
    <form
      className="media-form"
      onSubmit={(event) => {
        event.preventDefault();
        onRename(name);
      }}
    >
      <label className="vg-field">
        {t`Nom`}
        <input className="vg-input" required maxLength={40} value={name} onChange={(event) => setName(event.target.value)} />
      </label>
      <div className="actions">
        <button type="submit" className="vg-button" disabled={name.trim() === media.name}>
          {t`Renommer`}
        </button>
        {onPortrait && (
          <button type="button" className="vg-button" onClick={onPortrait}>
            {t`Prendre comme portrait`}
          </button>
        )}
        {onPawn && (
          <button type="button" className="vg-button" aria-pressed={media.pawn} onClick={onPawn}>
            {t`Pion sur les cartes`}
          </button>
        )}
        <button type="button" className="vg-button is-danger" onClick={() => (sure ? onRemove() : setSure(true))}>
          {sure ? t`Oui, retirer « ${media.name} »` : t`Retirer`}
        </button>
      </div>
    </form>
  );
}
