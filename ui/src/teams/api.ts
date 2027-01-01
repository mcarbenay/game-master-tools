import { call, request } from '../table/api';

interface Imported {
  name: string;
  updatedAt: string;
  /** Last change of the copy already here, when nothing was done. */
  known: string | null;
}

export const importTeam = (file: File, replace: boolean) =>
  call<Imported>(`/teams?replace=${replace}`, { method: 'POST', body: file });

/** For a character of this player. */
export const addOwnMedia = (characterId: string, file: File) =>
  request(`/room/media?character=${characterId}&name=${encodeURIComponent(file.name)}`, { method: 'POST', body: file });

export const addTeamMedia = (teamId: string, characterId: string | null, file: File) =>
  call(`/teams/${teamId}/media?${characterId ? `character=${characterId}&` : ''}name=${encodeURIComponent(file.name)}`, {
    method: 'POST',
    body: file,
  });

export const teamFile = (id: string) => `/table/teams/${id}/file`;
export const teamJournal = (id: string) => `/table/teams/${id}/journal`;
