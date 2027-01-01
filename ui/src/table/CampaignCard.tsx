import { useState } from 'react';
import type { TeamSummary } from '../teams/types';
import type { Remote, Send } from '../ambiance/useRemote';
import { gameName, type InstalledCampaign } from './types';
import { locale, t } from '../i18n';

const day = new Intl.DateTimeFormat(locale, { day: 'numeric', month: 'long', year: 'numeric' });

const NEW = 'new';

interface Props {
  campaign: InstalledCampaign;
  teams: TeamSummary[];
  send: Send;
  ask: Remote['ask'];
}

export function CampaignCard({ campaign, teams, send, ask }: Props) {
  const [unfolded, setUnfolded] = useState(false);
  const [confirming, setConfirming] = useState(false);
  const { id, name, sessions } = campaign;
  // Those who played it last, then those of the same game.
  const playedAt = (team: TeamSummary) => team.campaigns.find((run) => run.id === id)?.lastPlayed ?? '';
  const sorted = [...teams].sort(
    (a, b) => playedAt(b).localeCompare(playedAt(a)) || Number(b.game === campaign.game) - Number(a.game === campaign.game),
  );
  const fitting = sorted.find((team) => playedAt(team) || team.game === campaign.game);
  const [chosen, setChosen] = useState<string | null>(null);
  const [newName, setNewName] = useState('');
  const teamId = chosen ?? fitting?.id ?? NEW;
  const reached = teams.find((team) => team.id === teamId)?.campaigns.find((run) => run.id === id)?.sessionId;
  const next = sessions.find((s) => s.id === reached) ?? sessions[0] ?? null;

  const launch = async (sessionId: string | null) => {
    const team = teams.some((one) => one.id === teamId) ? teamId : await ask<string>('CreateTeam', newName, campaign.game);
    if (!team) return;
    setChosen(team);
    await send('Launch', id, sessionId, team);
  };
  const others = sessions.filter((s) => s !== next);

  return (
    <article className="campaign" aria-label={name}>
      <h3>{name}</h3>
      <p className="vg-quiet">
        {t`${gameName(campaign.game, campaign.system)}, version du ${day.format(new Date(campaign.exportedAt))}`}
      </p>
      {teams.length > 0 && (
        <label className="vg-field">
          {t`Équipe`}
          <select className="vg-input" value={teamId} onChange={(event) => setChosen(event.target.value)}>
            {sorted.map((team) => (
              <option key={team.id} value={team.id}>
                {team.name}
              </option>
            ))}
            <option value={NEW}>{t`Nouvelle équipe…`}</option>
          </select>
        </label>
      )}
      {teamId === NEW && (
        <label className="vg-field">
          {t`Nom de la nouvelle équipe`}
          <input
            className="vg-input"
            maxLength={60}
            placeholder={t`Première équipe`}
            value={newName}
            onChange={(event) => setNewName(event.target.value)}
          />
        </label>
      )}
      <div className="campaign-actions">
        <button
          type="button"
          className="vg-button is-primary"
          onClick={() => void launch(next?.id ?? null)}
        >
          {next ? t`Lancer « ${next.name} »` : t`Lancer`}
        </button>
        <button type="button" className="vg-link" aria-expanded={unfolded} onClick={() => setUnfolded(!unfolded)}>
          {unfolded ? t`Masquer` : others.length > 0 ? t`Autres sessions` : t`Options`}
        </button>
      </div>
      {unfolded && (
        <div className="campaign-actions">
          {others.map((session) => (
            <button
              key={session.id}
              type="button"
              className="vg-button"
              onClick={() => void launch(session.id)}
            >
              {session.name}
            </button>
          ))}
          <button
            type="button"
            className="vg-button is-danger"
            onClick={() => (confirming ? void send('DeleteCampaign', id) : setConfirming(true))}
          >
            {confirming ? t`Oui, retirer « ${name} »` : t`Retirer de la table`}
          </button>
        </div>
      )}
    </article>
  );
}
