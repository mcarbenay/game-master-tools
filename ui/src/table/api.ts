import type { CampaignTexts, InstallResult, WorkshopCampaign } from './types';
import { t } from '../i18n';

/** Throws an error whose message can be shown. */
export async function call<T>(path: string, options?: RequestInit): Promise<T> {
  let response: Response;
  try {
    response = await fetch(`/table${path}`, options);
  } catch {
    throw new Error(t`La table ne répond pas. Vérifie le Wi-Fi, puis réessaie.`);
  }
  if (!response.ok) {
    const reason = response.status === 400 ? await response.text() : '';
    throw new Error(reason || t`La table n'a pas pu le faire. Réessaie.`);
  }
  return (await response.json()) as T;
}

export const installFile = (file: File) => call<InstallResult>('/campaigns', { method: 'POST', body: file });

/** For the game master alone. */
export const readTexts = () => call<CampaignTexts>('/story');

export const listWorkshop = () => call<WorkshopCampaign[]>('/workshop');

export const installFromWorkshop = ({ id, name }: WorkshopCampaign) =>
  call<InstallResult>(`/workshop/${id}?name=${encodeURIComponent(name)}`, { method: 'POST' });
