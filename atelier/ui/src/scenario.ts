import type { Scene, Session } from './api';
import type { DocumentStore } from './documentStore';
import { mentionedIds } from './text';
import { locale, t } from './i18n';

interface Ordered {
  id: string;
  position: number;
}

export const inOrder = <T extends Ordered>(documents: T[]) =>
  [...documents].sort((a, b) => a.position - b.position || a.id.localeCompare(b.id));

export const lastPosition = (documents: Ordered[]) => Math.max(0, ...documents.map((document) => document.position)) + 1;

/** Below this, there would soon be no number left between two neighbours. */
const SMALLEST_GAP = 1e-6;

/**
 * The positions to change so that an item comes at an index of the others. One is enough most of the time,
 * so that two people who sort the same list hardly ever disturb each other.
 */
export function placeAt(others: Ordered[], id: string, wantedIndex: number): Ordered[] {
  const sorted = inOrder(others.filter((other) => other.id !== id));
  const index = Math.min(wantedIndex, sorted.length);
  const before = sorted[index - 1];
  const after = sorted[index];
  if (!after) return [{ id, position: (before?.position ?? 0) + 1 }];
  if (!before) return [{ id, position: after.position - 1 }];
  if (after.position - before.position > SMALLEST_GAP) return [{ id, position: (before.position + after.position) / 2 }];
  const all = [...sorted.slice(0, index), { id, position: 0 }, ...sorted.slice(index)];
  return all.map((item, rank) => ({ id: item.id, position: rank + 1 }));
}

export function moveSession(store: DocumentStore<Session>, sessions: Session[], id: string, index: number) {
  for (const { id: moved, position } of placeAt(sessions, id, index)) store.edit(moved, { position });
}

/** Moves a scene inside its session, or into another one. */
export function moveScene(store: DocumentStore<Scene>, scenes: Scene[], id: string, sessionId: string | null, index: number) {
  const siblings = scenes.filter((scene) => scene.sessionId === sessionId);
  for (const { id: moved, position } of placeAt(siblings, id, index)) {
    store.edit(moved, moved === id ? { position, sessionId } : { position });
  }
}

/** The entries of a scene: those that its text mentions, and those added by hand. */
export const loreIdsOf = (scene: Scene) => new Set([...mentionedIds(scene.text), ...scene.loreIds]);

/** What is still to be prepared, among what exists in the campaign. */
export function missingIn(scene: Scene, ambianceIds: Set<string>, imageIds: Set<string>, mapIds: Set<string>) {
  return [
    !scene.text.trim() && t`texte`,
    !(scene.ambianceId && ambianceIds.has(scene.ambianceId)) && t`ambiance`,
    !(scene.imageId && imageIds.has(scene.imageId)) && !(scene.mapId && mapIds.has(scene.mapId)) && t`illustration ou carte`,
  ].filter((part) => part !== false);
}

export const sceneAddress = (root: string, scene: Scene) =>
  scene.sessionId ? `${root}/session?session=${scene.sessionId}&scene=${scene.id}` : `${root}/steps?scene=${scene.id}`;

const days = new Intl.DateTimeFormat(locale, { day: 'numeric', month: 'long', year: 'numeric' });

/** Read as noon, so that the time zone cannot change the day. */
export const formatDate = (date: string) => days.format(new Date(`${date}T12:00`));

/** Type of the data carried when a scene is dragged. */
export const DRAGGED_SCENE = 'application/x-atelier-scene';
