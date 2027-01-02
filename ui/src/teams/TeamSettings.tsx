import { useState } from 'react';
import type { Remote } from '../ambiance/useRemote';
import type { TableStatus } from '../table/types';
import { t } from '../i18n';
import { teamFile } from './api';
import { MasterMedias } from './MasterMedias';
import { TextField } from './TextField';
import type { TeamSummary } from './types';

/** What belongs to the whole team, its copies, and its end. */
export function TeamSettings({ team, table, remote }: { team: TeamSummary; table: TableStatus; remote: Remote }) {
  const { send, state } = remote;
  const [sure, setSure] = useState(false);
  return (
    <div className="two-columns">
      <section>
        <TextField label={t`Nom de l'équipe`} value={team.name} required onSave={(name) => void send('RenameTeam', team.id, name)} />
        <h2>{t`Images et sons de l'équipe`}</h2>
        <MasterMedias teamId={team.id} characterId={null} owner={team.name} medias={team.medias} send={send} voice={state?.voice ?? null} />
      </section>
      <section>
        <h2>{t`Sauvegarde`}</h2>
        <p className="vg-quiet">
          {!table.workshop
            ? t`Avec l'adresse de l'atelier, à donner dans les réglages, l'équipe y serait copiée toute seule.`
            : team.sentAt
              ? t`L'atelier a la dernière version.`
              : t`L'atelier recevra les derniers changements tout seul, dès qu'il répondra.`}
        </p>
        <div className="actions">
          {table.workshop && (
            <button type="button" className="vg-button" onClick={() => void send('SendTeam', team.id)}>
              {t`Envoyer maintenant`}
            </button>
          )}
          <a className="vg-button" href={teamFile(team.id)} download>
            {t`Exporter dans un fichier`}
          </a>
        </div>
        <h2>{t`Supprimer`}</h2>
        <p className="vg-quiet">{t`Ses fiches et son journal partent avec elle.`}</p>
        <div>
          <button
            type="button"
            className="vg-button is-danger"
            onClick={() => (sure ? void send('DeleteTeam', team.id) : setSure(true))}
          >
            {sure ? t`Oui, supprimer l'équipe, ses fiches et son journal` : t`Supprimer l'équipe`}
          </button>
        </div>
      </section>
    </div>
  );
}
