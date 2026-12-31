import { useSyncExternalStore } from 'react';
import { HttpError, type Collection, type Versioned } from './api';

export type SaveStatus =
  | 'saved'
  | 'pending'
  | 'saving'
  /** Not sent: a document needs a name. */
  | 'unnamed'
  /** The server did not answer; another attempt is scheduled. */
  | 'offline'
  /** The server will not take this content; retrying as is would not help. */
  | 'refused'
  /** Someone else saved first; the person has to choose. */
  | 'conflict'
  /** Someone else deleted it. */
  | 'deleted';

export interface Entry<T> {
  document: T;
  status: SaveStatus;
  /** The version saved by someone else, when in conflict. */
  theirs?: T;
  /** Changes when the content is replaced from outside, so that editors reload it. */
  epoch: number;
}

export interface Snapshot<T> {
  loading: 'waiting' | 'ready' | 'failed' | 'missing';
  entries: Entry<T>[];
  /** The last deletion, while it can be undone. */
  undoable: { id: string; name: string } | null;
}

const SAVE_DELAY = 700;
const RETRY_DELAY = 5000;

/**
 * Holds the documents being edited and saves them in the background.
 * It outlives the screens, so leaving a page never loses the last words typed.
 */
export class DocumentStore<T extends Versioned> {
  private entries = new Map<string, Entry<T>>();
  private timers = new Map<string, ReturnType<typeof setTimeout>>();
  private saves = new Map<string, Promise<void>>();
  private lastSent = new Map<string, T>();
  private removed = new Set<string>();
  private listeners = new Set<() => void>();
  private snapshot: Snapshot<T> = { loading: 'waiting', entries: [], undoable: null };

  constructor(private readonly collection: Collection<T>) {}

  subscribe = (listener: () => void) => {
    this.listeners.add(listener);
    return () => this.listeners.delete(listener);
  };

  getSnapshot = () => this.snapshot;

  async refresh() {
    const known = [...this.entries.keys()];
    let incoming: T[];
    try {
      incoming = await this.collection.list();
    } catch (error) {
      const missing = error instanceof HttpError && error.status === 404;
      if (missing) this.publish({ loading: 'missing' });
      else if (this.snapshot.loading !== 'ready') this.publish({ loading: 'failed' });
      return;
    }

    const listed = new Set(incoming.map((document) => document.id));
    for (const id of known) if (!listed.has(id) && this.entries.get(id)?.status === 'saved') this.entries.delete(id);
    this.receive(incoming);
    this.publish({ loading: 'ready' });
  }

  /** Adds or updates documents that were read some other way than by a refresh. */
  absorb(incoming: T[]) {
    this.receive(incoming);
    this.publish();
  }

  async create(body: object): Promise<T> {
    const document = await this.collection.create(body);
    this.entries.set(document.id, { document, status: 'saved', epoch: 0 });
    this.publish();
    return document;
  }

  edit(id: string, changes: Partial<T>) {
    const entry = this.entries.get(id);
    if (!entry) return;
    const document = { ...entry.document, ...changes };
    const waitsForChoice = entry.status === 'conflict' || entry.status === 'deleted';
    this.entries.set(id, { ...entry, document, status: waitsForChoice ? entry.status : 'pending' });
    if (!waitsForChoice) this.schedule(id, SAVE_DELAY);
    this.publish();
  }

  /** Sends right away everything that is still waiting. */
  async flush() {
    await Promise.all([...new Set([...this.timers.keys(), ...this.saves.keys()])].map((id) => this.save(id)));
  }

  async remove(id: string) {
    await this.save(id);
    const entry = this.entries.get(id);
    if (!entry) return;
    await this.collection.remove(id).catch((error: unknown) => {
      if (!(error instanceof HttpError && error.status === 404)) throw error;
    });
    this.cancel(id);
    this.entries.delete(id);
    this.removed.add(id);
    this.publish({ undoable: { id, name: entry.document.name } });
  }

  async undoRemoval() {
    const { undoable } = this.snapshot;
    if (!undoable) return;
    const document = await this.collection.restore(undoable.id);
    this.removed.delete(document.id);
    this.entries.set(document.id, { document, status: 'saved', epoch: 0 });
    this.publish({ undoable: null });
  }

  forgetRemoval() {
    this.publish({ undoable: null });
  }

  keepMine(id: string) {
    const entry = this.entries.get(id);
    if (!entry?.theirs) return;
    this.rebase(entry, entry.theirs);
    void this.save(id);
  }

  takeTheirs(id: string) {
    const entry = this.entries.get(id);
    if (!entry?.theirs) return;
    this.replace(entry, entry.theirs);
    this.publish();
  }

  /** After a deletion made elsewhere: puts the document back with the local content. */
  async bringBack(id: string) {
    const restored = await this.collection.restore(id);
    const entry = this.entries.get(id);
    if (!entry) return;
    this.rebase(entry, restored);
    await this.save(id);
  }

  /** What is being edited here is never replaced. */
  private receive(incoming: T[]) {
    for (const document of incoming) {
      const entry = this.entries.get(document.id);
      if (!entry) {
        if (!this.removed.has(document.id)) this.entries.set(document.id, { document, status: 'saved', epoch: 0 });
      } else if (entry.status === 'saved' && document.version > entry.document.version) {
        this.replace(entry, document);
      } else if (entry.status === 'saved' && document.version === entry.document.version) {
        // What the server changes by itself, such as the path of a file, leaves the version alone.
        this.entries.set(document.id, { ...entry, document });
      }
    }
  }

  private replace(entry: Entry<T>, document: T) {
    this.entries.set(document.id, { document, status: 'saved', epoch: entry.epoch + 1 });
  }

  /** Keeps the local content, on top of the newer version. */
  private rebase(entry: Entry<T>, newer: T) {
    const document = { ...entry.document, version: newer.version };
    this.entries.set(newer.id, { document, status: 'pending', epoch: entry.epoch });
    this.schedule(newer.id, 0);
  }

  private schedule(id: string, delay: number) {
    this.cancel(id);
    this.timers.set(
      id,
      setTimeout(() => void this.save(id), delay),
    );
  }

  private cancel(id: string) {
    clearTimeout(this.timers.get(id));
    this.timers.delete(id);
  }

  /** One request at a time per document: the next one needs the version returned by the previous one. */
  private async save(id: string): Promise<void> {
    const running = this.saves.get(id);
    if (running) {
      await running;
      return this.save(id);
    }
    if (!this.timers.has(id)) return;
    this.cancel(id);
    const save = this.send(id).finally(() => this.saves.delete(id));
    this.saves.set(id, save);
    await save;
  }

  private async send(id: string) {
    const entry = this.entries.get(id);
    if (!entry) return;
    const sent = entry.document;
    if (!sent.name.trim()) return this.setStatus(id, 'unnamed');

    this.setStatus(id, 'saving');
    try {
      const saved = await this.collection.save(sent);
      // Only the version is taken back: the server's copy would erase what was typed meanwhile.
      this.update(id, (current) => ({
        ...current,
        document: { ...current.document, version: saved.version, updatedAt: saved.updatedAt },
        status: current.document === sent ? 'saved' : 'pending',
      }));
    } catch (error) {
      this.handleFailure(id, sent, error);
    }
  }

  private handleFailure(id: string, sent: T, error: unknown) {
    const status = error instanceof HttpError ? error.status : 0;
    if (status === 409) {
      const theirs = (error as HttpError).body as T;
      const lost = this.lastSent.get(id);
      const current = this.entries.get(id);
      // An earlier save went through but its answer got lost: this is our own text, not a conflict.
      if (lost && current && sameContent(lost, theirs)) {
        this.lastSent.delete(id);
        this.rebase(current, theirs);
        this.publish();
      } else {
        this.cancel(id);
        this.update(id, (entry) => ({ ...entry, status: 'conflict', theirs }));
      }
    } else if (status === 404) {
      this.cancel(id);
      this.setStatus(id, 'deleted');
    } else if (status >= 400 && status < 500) {
      this.setStatus(id, 'refused');
    } else {
      this.lastSent.set(id, sent);
      this.schedule(id, RETRY_DELAY);
      this.setStatus(id, 'offline');
    }
  }

  private setStatus(id: string, status: SaveStatus) {
    this.update(id, (entry) => ({ ...entry, status }));
  }

  private update(id: string, change: (entry: Entry<T>) => Entry<T>) {
    const entry = this.entries.get(id);
    if (!entry) return;
    this.entries.set(id, change(entry));
    this.publish();
  }

  private publish(changes: Partial<Snapshot<T>> = {}) {
    this.snapshot = { ...this.snapshot, ...changes, entries: [...this.entries.values()] };
    for (const listener of this.listeners) listener();
  }
}

function sameContent<T extends Versioned>(sent: T, stored: T) {
  const comparable = (document: T): T => ({ ...document, name: document.name.trim(), version: 0, updatedAt: '' });
  const [a, b] = [comparable(sent), comparable(stored)];
  return (Object.keys(b) as (keyof T)[]).every((key) => JSON.stringify(a[key]) === JSON.stringify(b[key]));
}

export const useStore = <T extends Versioned>(store: DocumentStore<T>) =>
  useSyncExternalStore(store.subscribe, store.getSnapshot);
