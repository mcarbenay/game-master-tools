import { useCallback, useEffect, useState } from 'react';
import { teams, type Team, type TeamSummary } from './teams';

type Loading = 'waiting' | 'ready' | 'failed';

/** Reads something again each time the person comes back to the page: the tables send their teams on their own. */
export function useReading<T>(read: () => Promise<T>, key: string) {
  const [state, setState] = useState<{ key: string; loading: Loading; value: T | null }>({ key, loading: 'waiting', value: null });
  const [round, setRound] = useState(0);
  const reload = useCallback(() => setRound((done) => done + 1), []);

  useEffect(() => {
    let left = false;
    const load = () =>
      read().then(
        (value) => !left && setState({ key, loading: 'ready', value }),
        () => !left && setState((known) => ({ key, loading: 'failed', value: known.key === key ? known.value : null })),
      );
    void load();
    window.addEventListener('focus', load);
    return () => {
      left = true;
      window.removeEventListener('focus', load);
    };
    // "read" only depends on the key.
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [key, round]);

  return { ...(state.key === key ? state : { key, loading: 'waiting' as Loading, value: null }), reload };
}

export const useTeams = () => useReading<TeamSummary[]>(teams.list, '');

/** The teams that have played a campaign. */
export const useTeamsOf = (campaignId: string) =>
  useReading<Team[]>(async () => {
    const list = await teams.list();
    return Promise.all(list.filter((team) => team.campaigns.includes(campaignId)).map((team) => teams.read(team.id)));
  }, campaignId);

export const useTeam = (id: string) => useReading<Team>(() => teams.read(id), id);
