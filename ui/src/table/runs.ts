import type { TeamSummary } from '../teams/types';

/** What a team has played of a campaign, or undefined. */
export const runOf = (team: TeamSummary, campaignId: string) => team.campaigns.find((run) => run.id === campaignId);

/** The team that played a campaign last. */
export const lastRunOf = (teams: TeamSummary[], campaignId: string) =>
  teams
    .flatMap((team) => {
      const run = runOf(team, campaignId);
      return run ? [{ team, run }] : [];
    })
    .sort((a, b) => (b.run.lastPlayed ?? '').localeCompare(a.run.lastPlayed ?? ''))[0];
