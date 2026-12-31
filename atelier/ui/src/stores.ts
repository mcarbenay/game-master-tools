import { collectionAt, type Campaign, type LoreEntry } from './api';
import { DocumentStore } from './documentStore';

export const campaigns = new DocumentStore<Campaign>(collectionAt('/api/campagnes'));

const loreByCampaign = new Map<string, DocumentStore<LoreEntry>>();

/** Stays in memory when leaving the campaign, so that a save in progress can finish. */
export function loreOf(campaignId: string) {
  let store = loreByCampaign.get(campaignId);
  if (!store) {
    store = new DocumentStore<LoreEntry>(collectionAt(`/api/campagnes/${campaignId}/fiches`));
    loreByCampaign.set(campaignId, store);
  }
  return store;
}

const all = () => [campaigns, ...loreByCampaign.values()];

export const refreshAll = () => all().forEach((store) => void store.refresh());
export const flushAll = () => all().forEach((store) => store.flush());
export const hasUnsavedWork = () =>
  all().some((store) => store.getSnapshot().entries.some((entry) => entry.status !== 'saved'));
