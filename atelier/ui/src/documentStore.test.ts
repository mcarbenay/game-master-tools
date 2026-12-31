import { afterEach, beforeEach, expect, test, vi } from 'vitest';
import { HttpError, type Collection, type Versioned } from './api';
import { DocumentStore } from './documentStore';

interface Note extends Versioned {
  text: string;
}

const note = (changes: Partial<Note> = {}): Note => ({ id: 'a', version: 1, name: 'Auberge', updatedAt: '', text: '', ...changes });

/** A server that keeps one version number per document, like the real one. */
class FakeServer implements Collection<Note> {
  documents = new Map([['a', note()]]);
  saves: Note[] = [];
  /** Runs instead of answering, once. */
  accident: ((document: Note) => void) | null = null;

  list = async () => [...this.documents.values()];
  create = async () => note();
  save = async (document: Note) => {
    this.saves.push(document);
    const current = this.documents.get(document.id);
    if (!current) throw new HttpError(404, '');
    if (current.version !== document.version) throw new HttpError(409, current);
    const accident = this.accident;
    this.accident = null;
    if (accident) {
      accident(document);
      throw new TypeError('Failed to fetch');
    }
    return this.write(document);
  };
  remove = async (id: string) => this.documents.delete(id);
  restore = async () => this.write(note({ version: 5 }));

  write(document: Note) {
    const saved = { ...document, name: document.name.trim(), version: document.version + 1 };
    this.documents.set(saved.id, saved);
    return saved;
  }
}

let server: FakeServer;
let store: DocumentStore<Note>;
const entry = () => store.getSnapshot().entries[0];

beforeEach(async () => {
  vi.useFakeTimers();
  server = new FakeServer();
  store = new DocumentStore(server);
  await store.refresh();
});
afterEach(() => vi.useRealTimers());

test('groups what is typed quickly into one save', async () => {
  store.edit('a', { text: 'Tr' });
  await vi.advanceTimersByTimeAsync(200);
  store.edit('a', { text: 'Trente maisons' });
  await vi.advanceTimersByTimeAsync(1000);
  expect(server.saves).toHaveLength(1);
  expect(server.documents.get('a')?.text).toBe('Trente maisons');
  expect(entry().status).toBe('saved');
});

test('keeps and saves what is typed while a save is running', async () => {
  let answer = () => {};
  const save = server.save;
  server.save = async (document) => {
    await new Promise<void>((resolve) => (answer = resolve));
    return save(document);
  };
  store.edit('a', { text: 'un' });
  await vi.advanceTimersByTimeAsync(1000);
  store.edit('a', { text: 'un deux' });
  await vi.advanceTimersByTimeAsync(1000);
  answer();
  await vi.advanceTimersByTimeAsync(0);
  expect(entry().document.text).toBe('un deux');
  answer();
  await vi.advanceTimersByTimeAsync(1000);
  expect(server.documents.get('a')?.text).toBe('un deux');
  expect(entry().status).toBe('saved');
});

test('does not trim the name under the cursor', async () => {
  store.edit('a', { name: 'Le ' });
  await vi.advanceTimersByTimeAsync(1000);
  expect(entry().document.name).toBe('Le ');
});

test('does not send a document without a name', async () => {
  store.edit('a', { name: ' ' });
  await vi.advanceTimersByTimeAsync(1000);
  expect(server.saves).toHaveLength(0);
  expect(entry().status).toBe('unnamed');
});

test('tries again when the server does not answer', async () => {
  server.accident = () => {};
  store.edit('a', { text: 'neuf' });
  await vi.advanceTimersByTimeAsync(1000);
  expect(entry().status).toBe('offline');
  await vi.advanceTimersByTimeAsync(6000);
  expect(server.documents.get('a')?.text).toBe('neuf');
  expect(entry().status).toBe('saved');
});

test('does not mistake its own save for a conflict when only the answer was lost', async () => {
  server.accident = (document) => server.write(document);
  store.edit('a', { text: 'neuf' });
  await vi.advanceTimersByTimeAsync(1000);
  store.edit('a', { text: 'neuf et suite' });
  await vi.advanceTimersByTimeAsync(6000);
  expect(entry().status).toBe('saved');
  expect(server.documents.get('a')?.text).toBe('neuf et suite');
});

test.each([
  ['mine', 'le mien'],
  ['theirs', 'le leur'],
])('lets the person choose in a conflict: %s', async (choice, expected) => {
  server.write(note({ text: 'le leur' }));
  store.edit('a', { text: 'le mien' });
  await vi.advanceTimersByTimeAsync(1000);
  expect(entry().status).toBe('conflict');
  expect(server.documents.get('a')?.text).toBe('le leur');

  if (choice === 'mine') store.keepMine('a');
  else store.takeTheirs('a');
  await vi.advanceTimersByTimeAsync(1000);
  expect(entry().status).toBe('saved');
  expect(entry().document.text).toBe(expected);
  expect(server.documents.get('a')?.text).toBe(expected);
});

test('a refresh brings the changes of others but never replaces unsaved text', async () => {
  server.write(note({ text: 'le leur' }));
  await store.refresh();
  expect(entry().document.text).toBe('le leur');
  expect(entry().epoch).toBe(1);

  store.edit('a', { text: 'le mien' });
  server.write({ ...server.documents.get('a')!, text: 'encore eux' });
  await store.refresh();
  expect(entry().document.text).toBe('le mien');
});

test('a document deleted elsewhere can be put back with the local text', async () => {
  server.documents.clear();
  store.edit('a', { text: 'le mien' });
  await vi.advanceTimersByTimeAsync(1000);
  expect(entry().status).toBe('deleted');
  await store.bringBack('a');
  await vi.advanceTimersByTimeAsync(1000);
  expect(entry().status).toBe('saved');
  expect(server.documents.get('a')?.text).toBe('le mien');
});

test('saves the last words before deleting, then undoes the deletion', async () => {
  store.edit('a', { text: 'derniers mots' });
  await store.remove('a');
  expect(server.saves.at(-1)?.text).toBe('derniers mots');
  expect(store.getSnapshot().entries).toHaveLength(0);
  await store.undoRemoval();
  expect(store.getSnapshot().entries).toHaveLength(1);
});

test('a refresh takes what the server changed without a new version, and keeps the editor open', async () => {
  server.documents.set('a', note({ text: 'déplacé' }));
  await store.refresh();
  expect(entry().document.text).toBe('déplacé');
  expect(entry().epoch).toBe(0);
});
