import { useCallback, useEffect } from 'react';
import type { Versioned } from './api';
import { useStore, type DocumentStore } from './documentStore';
import { ambiancesOf, loreOf, mapItemsOf, mapsOf, scenesOf, sessionsOf } from './stores';
import { useCampaignMedias } from './useCampaignMedias';

function useDocuments<T extends Versioned>(store: DocumentStore<T>) {
  const { loading, entries } = useStore(store);
  return { store, loading, entries, documents: entries.map((entry) => entry.document) };
}

export type CampaignContent = ReturnType<typeof useCampaignContent>;

/** Everything that a campaign contains, kept up to date. */
export function useCampaignContent(id: string) {
  const lore = useDocuments(loreOf(id));
  const ambiances = useDocuments(ambiancesOf(id));
  const sessions = useDocuments(sessionsOf(id));
  const maps = useDocuments(mapsOf(id));
  const mapItems = useDocuments(mapItemsOf(id));
  const allScenes = useDocuments(scenesOf(id));
  const medias = useCampaignMedias(id);
  const { refresh: refreshMedias } = medias;

  const refreshDocuments = useCallback(() => {
    for (const store of [loreOf(id), ambiancesOf(id), sessionsOf(id), scenesOf(id), mapsOf(id), mapItemsOf(id)]) void store.refresh();
  }, [id]);
  useEffect(refreshDocuments, [refreshDocuments]);

  // The scenes of a deleted session stay in the database, to come back with it.
  const sessionIds = new Set(sessions.documents.map((session) => session.id));
  const scenes = allScenes.documents.filter((scene) => !scene.sessionId || sessionIds.has(scene.sessionId));

  return {
    lore,
    ambiances,
    maps,
    mapItems,
    sessions,
    scenes: { ...allScenes, documents: scenes },
    medias,
    states: [lore.loading, ambiances.loading, maps.loading, mapItems.loading, sessions.loading, allScenes.loading, medias.loading],
    refresh: () => {
      refreshDocuments();
      void refreshMedias();
    },
  };
}
