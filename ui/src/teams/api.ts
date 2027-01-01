import { call } from '../table/api';

interface Imported {
  name: string;
  updatedAt: string;
  /** Last change of the copy already here, when nothing was done. */
  known: string | null;
}

export const importTeam = (file: File, replace: boolean) =>
  call<Imported>(`/teams?replace=${replace}`, { method: 'POST', body: file });

export const teamFile = (id: string) => `/table/teams/${id}/file`;
export const teamJournal = (id: string) => `/table/teams/${id}/journal`;
