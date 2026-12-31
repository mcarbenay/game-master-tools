import { collectionAt, type Ambiance, type Campaign, type GameMap, type LoreEntry, type Media, type Scene, type Session, type Versioned } from './api';
import { DocumentStore } from './documentStore';

export const campaigns = new DocumentStore<Campaign>(collectionAt('/api/campagnes'));

/** Only the medias seen so far: the library is too large to be loaded whole. */
export const medias = new DocumentStore<Media>(collectionAt('/api/medias'));

/** One store per campaign. It stays in memory, so that a save in progress can finish. */
function perCampaign<T extends Versioned>(name: string) {
  const stores = new Map<string, DocumentStore<T>>();
  const of = (campaignId: string) => {
    let store = stores.get(campaignId);
    if (!store) {
      store = new DocumentStore<T>(collectionAt(`/api/campagnes/${campaignId}/${name}`));
      stores.set(campaignId, store);
    }
    return store;
  };
  return { of, all: () => [...stores.values()] };
}

const lore = perCampaign<LoreEntry>('fiches');
const ambiances = perCampaign<Ambiance>('ambiances');
const sessions = perCampaign<Session>('sessions');
const scenes = perCampaign<Scene>('scenes');
const maps = perCampaign<GameMap>('cartes');

export const loreOf = lore.of;
export const ambiancesOf = ambiances.of;
export const sessionsOf = sessions.of;
export const scenesOf = scenes.of;
export const mapsOf = maps.of;

const refreshed = () => [campaigns, ...lore.all(), ...ambiances.all(), ...sessions.all(), ...scenes.all(), ...maps.all()];
const all = () => [...refreshed(), medias];

export const refreshAll = () => refreshed().forEach((store) => void store.refresh());
export const flushAll = () => Promise.all(all().map((store) => store.flush()));
export const hasUnsavedWork = () =>
  all().some((store) => store.getSnapshot().entries.some((entry) => entry.status !== 'saved'));
