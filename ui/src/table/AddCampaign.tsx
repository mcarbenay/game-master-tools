import { useEffect, useRef, useState } from 'react';
import type { Send } from '../ambiance/useRemote';
import { t } from '../i18n';
import { listWorkshop } from './api';
import { Cover } from './Cover';
import { dayOf } from './dates';
import { InstallStatus } from './InstallStatus';
import { bare, gameName, smallCover, type InstalledCampaign, type TableStatus, type WorkshopCampaign } from './types';
import { useInstall } from './useInstall';
import { WorkshopAddress } from './WorkshopAddress';

/** What the workshop offers, and the files of other tables. */
export function AddCampaign({ table, send, onClose }: { table: TableStatus; send: Send; onClose: () => void }) {
  const picker = useRef<HTMLInputElement>(null);
  const install = useInstall(table);
  const [offered, setOffered] = useState<WorkshopCampaign[] | null>(null);
  const [searching, setSearching] = useState(false);
  const [problem, setProblem] = useState('');
  const [changing, setChanging] = useState(false);
  const { workshop } = table;
  const asking = changing || !workshop;

  useEffect(() => {
    if (!workshop) return;
    let left = false;
    setOffered(null);
    setProblem('');
    setSearching(true);
    listWorkshop()
      .then((list) => !left && setOffered(list))
      .catch((error: Error) => !left && setProblem(error.message))
      .finally(() => !left && setSearching(false));
    return () => {
      left = true;
    };
  }, [workshop]);

  return (
    <main className="page">
      <button type="button" className="back" onClick={onClose}>
        {t`Retour`}
      </button>
      <div className="page-head">
        <h1>{t`Ajouter une campagne`}</h1>
        <button type="button" className="vg-button" disabled={install.busy} onClick={() => picker.current?.click()}>
          {t`Choisir un fichier .vcampaign`}
        </button>
      </div>
      {/* No "accept": tablets do not know .vcampaign and would grey the file out. */}
      <input
        ref={picker}
        type="file"
        hidden
        aria-label={t`Fichier de campagne`}
        onChange={(event) => {
          const file = event.target.files?.[0];
          event.target.value = '';
          if (file) void install.fromFile(file);
        }}
      />
      {asking ? (
        <WorkshopAddress
          address={workshop}
          send={send}
          onSaved={() => setChanging(false)}
          onCancel={workshop ? () => setChanging(false) : undefined}
        />
      ) : (
        <p className="vg-quiet">
          {t`Dans l'atelier, à l'adresse ${bare(workshop)}`}{' '}
          <button type="button" className="vg-link" onClick={() => setChanging(true)}>
            {t`Changer l'adresse`}
          </button>
        </p>
      )}
      <InstallStatus install={install} />
      {searching && <p className="vg-quiet" role="status">{t`Recherche de l'atelier…`}</p>}
      {problem && (
        <div className="vg-notice" role="alert">
          <p>{problem}</p>
        </div>
      )}
      {offered && (
        <ul className="offered">
          {offered.map((campaign) => {
            const installed = table.campaigns.find((one) => one.id === campaign.id);
            const current = installed && isCurrent(installed, campaign);
            return (
              <li key={campaign.id}>
                <Cover
                  className="book"
                  address={campaign.coverId ? `/table/workshop/covers/${campaign.coverId}` : smallCover(installed?.cover ?? null)}
                />
                <div>
                  <strong className="vg-name">{campaign.name}</strong>
                  <span className="vg-quiet">{gameName(campaign.game, campaign.system)}</span>
                </div>
                <span className={current ? 'vg-quiet' : undefined}>{stateOf(campaign, installed)}</span>
                {!current && (
                  <button
                    type="button"
                    className={installed ? 'vg-button' : 'vg-button is-primary'}
                    aria-label={installed ? t`Mettre à jour ${campaign.name}` : t`Installer ${campaign.name}`}
                    disabled={install.busy}
                    onClick={() => void install.fromWorkshop(campaign)}
                  >
                    {installed ? t`Mettre à jour` : t`Installer`}
                  </button>
                )}
              </li>
            );
          })}
          {offered.length === 0 && <li className="vg-quiet">{t`L'atelier n'a pas encore de campagne.`}</li>}
        </ul>
      )}
    </main>
  );
}

/** An older workshop does not say when it changed: then it may have. */
const isCurrent = (installed: InstalledCampaign, { changedAt, systemVersion }: WorkshopCampaign) =>
  changedAt !== null &&
  Date.parse(changedAt) <= Date.parse(installed.exportedAt) &&
  (systemVersion ?? 0) <= (installed.systemVersion ?? 0);

function stateOf(campaign: WorkshopCampaign, installed: InstalledCampaign | undefined) {
  if (!installed) {
    if (campaign.sessions === null) return '';
    return campaign.sessions === 1 ? t`1 session` : t`${campaign.sessions} sessions`;
  }
  if (isCurrent(installed, campaign)) return t`Déjà à jour sur la table`;
  return campaign.changedAt === null ? t`Déjà sur la table` : t`Modifiée depuis le ${dayOf(installed.exportedAt)}`;
}
