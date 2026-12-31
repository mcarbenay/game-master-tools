import type { Person } from './types';
import { t } from '../i18n';

/** Throws an error whose message can be shown. */
async function call(path: string, method: string, body?: object): Promise<Response> {
  let response: Response;
  try {
    response = await fetch(`/accounts${path}`, {
      method,
      headers: body && { 'Content-Type': 'application/json' },
      body: body && JSON.stringify(body),
    });
  } catch {
    throw new Error(t`La table ne répond pas. Vérifie le Wi-Fi, puis réessaie.`);
  }
  if (response.ok) return response;
  throw new Error((response.status === 400 && (await response.text())) || t`La table n'a pas pu le faire. Réessaie.`);
}

export const whoAmI = async () => ((await (await call('/me', 'GET')).json()) as { person: Person | null }).person;
export const listPlayers = async () => (await (await call('/players', 'GET')).json()) as string[];
export const join = (name: string) => call('/players', 'POST', { name });
export const becomeGameMaster = (name: string) => call('/game-master', 'POST', { name });
export const acceptInvitation = (code: string) => call('/game-master/devices', 'POST', { code });
export const leave = () => call('/me', 'DELETE');
