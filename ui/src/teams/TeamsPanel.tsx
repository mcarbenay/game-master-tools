import { useRef, useState } from 'react';
import { gameName, type TableStatus } from '../table/types';
import { locale, t } from '../i18n';
import { importTeam } from './api';

const day = new Intl.DateTimeFormat(locale, { dateStyle: 'long' });
const moment = new Intl.DateTimeFormat(locale, { dateStyle: 'long', timeStyle: 'short' });

/** The teams of this table, on the home page. */
export function TeamsPanel({ table, onOpen }: { table: TableStatus; onOpen: (id: string) => void }) {
  const picker = useRef<HTMLInputElement>(null);
  const [busy, setBusy] = useState(false);
  const [done, setDone] = useState('');
  const [problem, setProblem] = useState('');
  const [conflict, setConflict] = useState<{ file: File; name: string; updatedAt: string; known: string } | null>(null);

  const receive = async (file: File, replace: boolean) => {
    setBusy(true);
    setDone('');
    setProblem('');
    setConflict(null);
    try {
      const { name, updatedAt, known } = await importTeam(file, replace);
      if (known) setConflict({ file, name, updatedAt, known });
      else setDone(t`« ${name} » est sur la table.`);
    } catch (error) {
      setProblem(error instanceof Error ? error.message : '');
    }
    setBusy(false);
  };

  return (
    <section aria-labelledby="teams">
      <h2 id="teams">{t`Équipes`}</h2>
      <ul className="workshop">
        {table.teams.map((team) => (
          <li key={team.id}>
            <div>
              <strong>{team.name}</strong>
              <br />
              <span className="vg-quiet">
                {[
                  nameOfGame(table, team.game),
                  team.characters.map((one) => one.name).join(', ') || t`aucun personnage`,
                  ...(team.lastPlayed ? [t`dernière partie le ${day.format(new Date(team.lastPlayed))}`] : []),
                ].join(' · ')}
              </span>
            </div>
            <button type="button" className="vg-button" aria-label={t`Ouvrir l'équipe ${team.name}`} onClick={() => onOpen(team.id)}>
              {t`Ouvrir`}
            </button>
          </li>
        ))}
        {table.teams.length === 0 && (
          <li className="vg-quiet">{t`La première équipe se crée en lançant une campagne.`}</li>
        )}
      </ul>
      <div>
        <button type="button" className="vg-button" disabled={busy} onClick={() => picker.current?.click()}>
          {t`Importer une équipe`}
        </button>
      </div>
      <input
        ref={picker}
        type="file"
        hidden
        aria-label={t`Fichier de l'équipe`}
        onChange={(event) => {
          const file = event.target.files?.[0];
          event.target.value = '';
          if (file) void receive(file, false);
        }}
      />
      {conflict && (
        <div className="vg-notice" role="alert">
          <p>
            {t`« ${conflict.name} » est déjà sur la table, modifiée le ${moment.format(new Date(conflict.known))}. Le fichier date du ${moment.format(new Date(conflict.updatedAt))}.`}
          </p>
          <div className="campaign-actions">
            <button type="button" className="vg-button is-danger" onClick={() => void receive(conflict.file, true)}>
              {t`Prendre celle du fichier`}
            </button>
            <button type="button" className="vg-button" onClick={() => setConflict(null)}>
              {t`Garder celle de la table`}
            </button>
          </div>
        </div>
      )}
      {done && <p role="status">{done}</p>}
      {problem && (
        <div className="vg-notice" role="alert">
          <p>{problem}</p>
        </div>
      )}
    </section>
  );
}

const nameOfGame = (table: TableStatus, game: string) =>
  gameName(game, table.campaigns.find((campaign) => campaign.game === game)?.system);
