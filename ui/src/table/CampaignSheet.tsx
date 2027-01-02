import { useState } from 'react';
import type { Remote } from '../ambiance/useRemote';
import { t } from '../i18n';
import { Cover } from './Cover';
import { dayOf } from './dates';
import { InstallStatus } from './InstallStatus';
import { runOf } from './runs';
import { gameName, type InstalledCampaign, type TableStatus } from './types';
import { useInstall } from './useInstall';

const NEW = 'new';

interface Props {
  campaign: InstalledCampaign;
  table: TableStatus;
  remote: Remote;
  /** Goes where the address of the workshop is asked. */
  onAdd: () => void;
}

/** A campaign, before it is played: with whom, and from which session. */
export function CampaignSheet({ campaign, table, remote, onAdd }: Props) {
  const { id, name, game, system, sessions, cover, exportedAt } = campaign;
  const { send, ask } = remote;
  const [chosenTeam, setChosenTeam] = useState<string | null>(null);
  const [newName, setNewName] = useState('');
  const [picked, setPicked] = useState<string | null>(null);
  const [confirming, setConfirming] = useState(false);
  const install = useInstall(table);

  // Those who played it last, then those of the same game.
  const playedAt = (team: (typeof table.teams)[number]) => runOf(team, id)?.lastPlayed ?? '';
  const teams = table.teams
    .filter((team) => team.game === game || runOf(team, id))
    .sort((a, b) => playedAt(b).localeCompare(playedAt(a)) || (b.lastPlayed ?? '').localeCompare(a.lastPlayed ?? ''));
  const team = chosenTeam === NEW ? undefined : (teams.find((one) => one.id === chosenTeam) ?? teams[0]);
  const reached = team && sessions.findIndex((session) => session.id === runOf(team, id)?.sessionId);
  const current = reached === undefined || reached < 0 ? 0 : reached;
  const session = sessions.find((one) => one.id === picked) ?? sessions[current];
  const again = reached !== undefined && reached >= 0 && session === sessions[reached];

  const choose = (next: string) => {
    setChosenTeam(next);
    setPicked(null);
  };

  const launch = async () => {
    const teamId = team?.id ?? (await ask<string>('CreateTeam', newName, game));
    if (!teamId) return;
    setChosenTeam(teamId);
    await send('Launch', id, session?.id ?? null, teamId);
  };

  return (
    <article aria-label={name}>
      <header className="sheet-picture">
        <Cover className="wide" address={cover} />
        <div>
          <p>{gameName(game, system)}</p>
          <h1>{name}</h1>
        </div>
      </header>
      <div className="sheet-body">
        <section aria-labelledby="with">
          <h2 id="with">{t`Équipe`}</h2>
          <div className="team-choice">
            {teams.map((one) => {
              const lastPlayed = playedAt(one) || one.lastPlayed;
              return (
                <button key={one.id} type="button" aria-pressed={one === team} onClick={() => choose(one.id)}>
                  {one.name}
                  <span className="vg-quiet">{lastPlayed ? t`jouée le ${dayOf(lastPlayed)}` : t`jamais jouée`}</span>
                </button>
              );
            })}
            {teams.length > 0 && (
              <button type="button" className="vg-link" aria-pressed={!team} onClick={() => choose(NEW)}>
                {t`Nouvelle équipe`}
              </button>
            )}
          </div>
          {!team && (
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
          <button type="button" className="vg-button is-primary" onClick={() => void launch()}>
            {!session ? t`Lancer` : again ? t`Reprendre « ${session.name} »` : t`Lancer « ${session.name} »`}
          </button>
        </section>
        {sessions.length > 0 && (
          <section aria-labelledby="sessions">
            <h2 id="sessions">{t`Sessions`}</h2>
            <ol className="sessions">
              {sessions.map((one, index) => (
                <li key={one.id} data-done={reached !== undefined && index < reached}>
                  <button type="button" aria-pressed={one === session} onClick={() => setPicked(one.id)}>
                    {one.name}
                  </button>
                </li>
              ))}
            </ol>
          </section>
        )}
      </div>
      <footer className="sheet-foot">
        <InstallStatus install={install} />
        <span className="vg-quiet">{t`Version de l'atelier du ${dayOf(exportedAt)}`}</span>
        <button
          type="button"
          className="vg-link"
          disabled={install.busy}
          onClick={() => (table.workshop ? void install.fromWorkshop(campaign) : onAdd())}
        >
          {t`Mettre à jour`}
        </button>
        {confirming ? (
          <>
            <button type="button" className="vg-button is-danger" onClick={() => void send('DeleteCampaign', id)}>
              {t`Oui, retirer « ${name} »`}
            </button>
            <button type="button" className="vg-link" onClick={() => setConfirming(false)}>
              {t`Annuler`}
            </button>
          </>
        ) : (
          <button type="button" className="vg-link" onClick={() => setConfirming(true)}>
            {t`Retirer de la table`}
          </button>
        )}
      </footer>
    </article>
  );
}
