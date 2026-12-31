export interface Versioned {
  id: string;
  version: number;
  name: string;
  updatedAt: string;
}

export type GameSystem = 'ars-magica' | 'cthulhu' | 'shadowrun' | 'autre';

export interface Campaign extends Versioned {
  game: GameSystem;
  text: string;
}

export type LoreType = 'lieu' | 'pnj' | 'groupe' | 'secret';

export interface LoreEntry extends Versioned {
  campaignId: string;
  type: LoreType;
  text: string;
  knownToPlayers: boolean;
  acting: string;
  rolls: string;
}

export class HttpError extends Error {
  constructor(
    readonly status: number,
    readonly body: unknown,
  ) {
    super(`HTTP ${status}`);
  }
}

async function send<T>(method: string, address: string, body?: object): Promise<T> {
  const answer = await fetch(address, {
    method,
    headers: body && { 'Content-Type': 'application/json' },
    body: body && JSON.stringify(body),
  });
  const text = await answer.text();
  const isJson = answer.headers.get('Content-Type')?.includes('json');
  const content: unknown = isJson && text ? JSON.parse(text) : text;
  if (!answer.ok) throw new HttpError(answer.status, content);
  return content as T;
}

/** The server side of a collection of documents that are edited in place. */
export interface Collection<T extends Versioned> {
  list(): Promise<T[]>;
  create(body: object): Promise<T>;
  save(document: T): Promise<T>;
  remove(id: string): Promise<unknown>;
  restore(id: string): Promise<T>;
}

export const collectionAt = <T extends Versioned>(address: string): Collection<T> => ({
  list: () => send('GET', address),
  create: (body) => send('POST', address, body),
  save: (document) => send('PUT', `${address}/${document.id}`, document),
  remove: (id) => send('DELETE', `${address}/${id}`),
  restore: (id) => send('PUT', `${address}/${id}/restauration`),
});
