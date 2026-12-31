import type { Person } from './types';

/** Throws an error whose message can be shown. */
async function call(path: string, method: string, body?: object): Promise<Response> {
  let response: Response;
  try {
    response = await fetch(`/comptes${path}`, {
      method,
      headers: body && { 'Content-Type': 'application/json' },
      body: body && JSON.stringify(body),
    });
  } catch {
    throw new Error('La table ne répond pas. Vérifie le Wi-Fi, puis réessaie.');
  }
  if (response.ok) return response;
  throw new Error((response.status === 400 && (await response.text())) || "La table n'a pas pu le faire. Réessaie.");
}

export const whoAmI = async () => ((await (await call('/moi', 'GET')).json()) as { person: Person | null }).person;
export const listPlayers = async () => (await (await call('/joueurs', 'GET')).json()) as string[];
export const join = (name: string) => call('/joueurs', 'POST', { name });
export const becomeGameMaster = (name: string) => call('/mj', 'POST', { name });
export const acceptInvitation = (code: string) => call('/mj/appareils', 'POST', { code });
export const leave = () => call('/moi', 'DELETE');
