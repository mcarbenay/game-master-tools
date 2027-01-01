import { useEffect, useState } from 'react';
import type { Remote } from '../ambiance/useRemote';
import type { TableStatus } from '../table/types';
import { locale, t } from '../i18n';
import { AddCharacter } from './AddCharacter';
import { teamFile, teamJournal } from './api';
import { CharacterOwners, playersText } from './CharacterOwners';
import { MasterMedias } from './MasterMedias';
import { JournalView } from './JournalView';
import type { TeamSummary } from './types';

const day = new Intl.DateTimeFormat(locale, { dateStyle: 'long' });

interface Props {
  team: TeamSummary;
  table: TableStatus;
  remote: Remote;
  closeLabel: string;
  onClose: () => void;
}

/** A team, outside of a game: its characters, its campaigns, its journal, and the copies of all that. */
export function TeamScreen({ team, table, remote, closeLabel, onClose }: Props) {
  const { send, people, connected, error, state } = remote;
  const voice = state?.voice ?? null;
  const [name, setName] = useState(team.name);
  useEffect(() => setName(team.name), [team.name]);
  const [openId, setOpenId] = useState<string | null>(null);
  const [sure, setSure] = useState(false);

  return (
    <div className="home vg">
      <header className="vg-tablebar">
        <img className="vg-emblem" src="/emblem.svg" alt="" />
        <h1 className="vg-name">{team.name}</h1>
        <button type="button" className="vg-button is-primary" onClick={onClose}>
          {closeLabel}
        </button>
      </header>
      <main className="settings-page">
        {(!connected || error) && (
          <div className="vg-notice" role="alert">
            <p>{error ?? t`Connexion perdue. Nouvelle tentative en cours…`}</p>
          </div>
        )}
        <section aria-labelledby="characters">
          <h2 id="characters">{t`Personnages`}</h2>
          {team.characters.map((one) => (
            <article key={one.id} className="card">
              <div className="zone-head">
                <h3>{one.name}</h3>
                <span className="vg-quiet">{playersText(one.players)}</span>
                <button
                  type="button"
                  className="vg-button"
                  aria-expanded={openId === one.id}
                  aria-label={t`Modifier ${one.name}`}
                  onClick={() => setOpenId(openId === one.id ? null : one.id)}
                >
                  {openId === one.id ? t`Fermer` : t`Modifier`}
                </button>
              </div>
              {openId === one.id && (
                <>
                  <MasterMedias teamId={team.id} characterId={one.id} owner={one.name} medias={one.medias} send={send} voice={voice} />
                  <CharacterOwners id={one.id} name={one.name} players={one.players} people={people} send={send} />
                </>
              )}
            </article>
          ))}
          <p className="vg-quiet">{t`Les fiches se remplissent pendant la partie.`}</p>
          <AddCharacter teamId={team.id} people={people} ask={remote.ask} />
        </section>

        <section aria-labelledby="medias">
          <h2 id="medias">{t`Images et sons de l'équipe`}</h2>
          <MasterMedias teamId={team.id} characterId={null} owner={team.name} medias={team.medias} send={send} voice={voice} />
        </section>

        <section aria-labelledby="campaigns">
          <h2 id="campaigns">{t`Campagnes jouées`}</h2>
          <ul className="workshop">
            {team.campaigns.map((run) => {
              const session = table.campaigns.find((campaign) => campaign.id === run.id)?.sessions.find((one) => one.id === run.sessionId);
              return (
                <li key={run.id}>
                  <div>
                    <strong>{run.name}</strong>
                    <br />
                    <span className="vg-quiet">
                      {[
                        ...(session ? [t`arrivée à « ${session.name} »`] : []),
                        ...(run.lastPlayed ? [t`dernière partie le ${day.format(new Date(run.lastPlayed))}`] : []),
                      ].join(', ')}
                    </span>
                  </div>
                </li>
              );
            })}
            {team.campaigns.length === 0 && <li className="vg-quiet">{t`Aucune pour l'instant.`}</li>}
          </ul>
        </section>

        <section aria-labelledby="journal">
          <h2 id="journal">{t`Journal`}</h2>
          <JournalView address={teamJournal(team.id)} version={0} />
        </section>

        <section aria-labelledby="copies">
          <h2 id="copies">{t`Sauvegarde`}</h2>
          <p className="vg-quiet">
            {!table.workshop
              ? t`Avec l'adresse de l'atelier, demandée par « Installer une campagne », l'équipe y serait copiée toute seule.`
              : team.sentAt
                ? t`L'atelier a la dernière version.`
                : t`L'atelier recevra les derniers changements tout seul, dès qu'il répondra.`}
          </p>
          <div className="campaign-actions">
            {table.workshop && (
              <button type="button" className="vg-button" onClick={() => void send('SendTeam', team.id)}>
                {t`Envoyer maintenant`}
              </button>
            )}
            <a className="vg-button" href={teamFile(team.id)} download>
              {t`Exporter dans un fichier`}
            </a>
          </div>
        </section>

        <section aria-labelledby="change">
          <h2 id="change">{t`Modifier l'équipe`}</h2>
          <form
            onSubmit={(event) => {
              event.preventDefault();
              void send('RenameTeam', team.id, name);
            }}
          >
            <label className="vg-field">
              {t`Nom de l'équipe`}
              <input className="vg-input" required maxLength={60} value={name} onChange={(event) => setName(event.target.value)} />
            </label>
            <button type="submit" className="vg-button" disabled={name === team.name}>
              {t`Renommer`}
            </button>
          </form>
          <div>
            <button
              type="button"
              className="vg-button is-danger"
              onClick={async () => {
                if (!sure) setSure(true);
                else if (await send('DeleteTeam', team.id)) onClose();
              }}
            >
              {sure ? t`Oui, supprimer l'équipe, ses fiches et son journal` : t`Supprimer l'équipe`}
            </button>
          </div>
        </section>
      </main>
    </div>
  );
}
