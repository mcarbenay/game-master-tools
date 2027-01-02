import type { CSSProperties } from 'react';
import { dayOf } from '../table/dates';
import type { TableStatus } from '../table/types';
import { t } from '../i18n';
import { teamJournal } from './api';
import { JournalView } from './JournalView';
import type { TeamSummary } from './types';

interface Props {
  team: TeamSummary;
  table: TableStatus;
  /** Changes with the journal of the game being played. */
  journal: number;
  /** null while a game is on: there is no choosing another one. */
  onCampaign: ((id: string) => void) | null;
}

/** Where the team stands in each campaign, and what happened. */
export function RunsTab({ team, table, journal, onCampaign }: Props) {
  return (
    <div className="two-columns">
      <section>
        <h2>{t`Campagnes`}</h2>
        {team.campaigns.length === 0 && <p className="vg-quiet">{t`Aucune pour l'instant.`}</p>}
        <ul className="runs">
          {team.campaigns.map((run) => {
            const sessions = table.campaigns.find((campaign) => campaign.id === run.id)?.sessions;
            const index = sessions?.findIndex((session) => session.id === run.sessionId) ?? -1;
            return (
              <li key={run.id}>
                {sessions && index >= 0 && (
                  <div className="vg-dial" style={{ '--fill': `${((index + 1) / sessions.length) * 100}%` } as CSSProperties}>
                    <strong aria-hidden="true">{`${index + 1}/${sessions.length}`}</strong>
                  </div>
                )}
                <div>
                  <strong>{run.name}</strong>
                  {sessions && index >= 0 && <span>{t`Session ${index + 1} sur ${sessions.length} : ${sessions[index].name}`}</span>}
                  {run.lastPlayed && <span className="vg-quiet">{t`jouée le ${dayOf(run.lastPlayed)}`}</span>}
                  {!sessions && <span className="vg-quiet">{t`Elle n'est plus sur la table.`}</span>}
                  {sessions && onCampaign && (
                    <button type="button" className="vg-link" aria-label={t`Ouvrir la campagne ${run.name}`} onClick={() => onCampaign(run.id)}>
                      {t`Ouvrir la campagne`}
                    </button>
                  )}
                </div>
              </li>
            );
          })}
        </ul>
      </section>
      <section>
        <h2>{t`Journal`}</h2>
        <JournalView address={teamJournal(team.id)} version={journal} />
      </section>
    </div>
  );
}
