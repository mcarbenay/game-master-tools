import type { Send } from '../ambiance/useRemote';
import type { ShownPicture } from '../people/types';
import { addTeamMedia } from './api';
import { Medias } from './Medias';
import type { Media } from './types';

interface Props {
  teamId: string;
  /** null for those of the whole team. */
  characterId: string | null;
  owner: string;
  medias: Media[];
  send: Send;
  /** Id of the sound being heard. */
  voice: string | null;
  /** During a game: only play and show. */
  live?: boolean;
  /** The pictures on the common screen. Left out when the team is not playing. */
  shown?: ShownPicture[];
}

/** The game master touches everything. */
export function MasterMedias({ teamId, characterId, owner, medias, send, voice, live = false, shown }: Props) {
  return (
    <Medias
      medias={medias}
      owner={owner}
      edit={
        live
          ? undefined
          : {
              add: (file) => addTeamMedia(teamId, characterId, file),
              rename: (id, name) => void send('RenameMedia', teamId, id, name),
              remove: (id) => void send('RemoveMedia', teamId, id),
              choosePortrait: characterId === null ? undefined : (id) => void send('SetPortrait', teamId, id),
              choosePawn: characterId === null ? undefined : (id, chosen) => void send('SetPawn', teamId, id, chosen),
            }
      }
      show={
        shown === undefined
          ? undefined
          : {
              pictures: shown,
              toggle: (id, on) => void (on ? send('HidePicture', id) : send('ShowPicture', id)),
              focus: (id) => void send('FocusPicture', id),
            }
      }
      play={{ id: voice, toggle: (id, on) => void (on ? send('StopTeamSound') : send('PlayTeamSound', teamId, id)) }}
    />
  );
}
