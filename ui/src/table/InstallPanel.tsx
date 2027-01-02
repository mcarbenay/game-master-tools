import { useRef, useState } from 'react';
import type { Send } from '../ambiance/useRemote';
import { installFile, installFromWorkshop, listWorkshop } from './api';
import { gameName, type InstallResult, type TableStatus, type WorkshopCampaign } from './types';
import { t } from '../i18n';

const megabytes = (bytes: number) => t`${Math.round(bytes / 1_000_000)} Mo`;

function resultText({ name, missing }: InstallResult) {
  const done = t`« ${name} » est sur la table.`;
  if (missing === 0) return done;
  return missing === 1
    ? `${done} ${t`Une image ou un son manquait dans le fichier.`}`
    : `${done} ${t`${missing} images ou sons manquaient dans le fichier.`}`;
}

export function InstallPanel({ table, send }: { table: TableStatus; send: Send }) {
  const picker = useRef<HTMLInputElement>(null);
  const [offered, setOffered] = useState<WorkshopCampaign[] | null>(null);
  const [asking, setAsking] = useState(false);
  const [address, setAddress] = useState(table.workshop ?? '');
  const [searching, setSearching] = useState(false);
  const [result, setResult] = useState('');
  const [problem, setProblem] = useState('');
  const { installing } = table;
  const busy = installing !== null || searching;

  const run = async (action: () => Promise<void>) => {
    setResult('');
    setProblem('');
    try {
      await action();
    } catch (error) {
      setProblem(error instanceof Error ? error.message : t`L'installation n'a pas abouti.`);
    }
  };

  const install = (start: () => Promise<InstallResult>) => run(async () => setResult(resultText(await start())));

  const search = () =>
    run(async () => {
      setOffered(null);
      setSearching(true);
      try {
        setOffered(await listWorkshop());
      } catch (error) {
        setAsking(true);
        throw error;
      } finally {
        setSearching(false);
      }
    });

  const saveAddress = async (event: React.FormEvent) => {
    event.preventDefault();
    if (!(await send('SetWorkshop', address))) return;
    setAsking(false);
    await search();
  };

  return (
    <section aria-labelledby="install">
      <h2 id="install">{t`Installer une campagne`}</h2>
      <div className="campaign-actions">
        <button
          type="button"
          className="vg-button"
          disabled={busy}
          onClick={() => (table.workshop ? void search() : setAsking(true))}
        >
          {t`Depuis l'atelier`}
        </button>
        <button type="button" className="vg-button" disabled={busy} onClick={() => picker.current?.click()}>
          {t`Depuis un fichier`}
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
          if (file) void install(() => installFile(file));
        }}
      />

      {asking && (
        <form onSubmit={(event) => void saveAddress(event)}>
          <label className="vg-field">
            {t`Adresse de l'atelier`}
            <input
              className="vg-input"
              required
              inputMode="url"
              autoCapitalize="off"
              autoCorrect="off"
              placeholder="192.168.1.20:5090"
              value={address}
              onChange={(event) => setAddress(event.target.value)}
            />
          </label>
          <button type="submit" className="vg-button is-primary" disabled={busy}>
            {t`Se connecter`}
          </button>
        </form>
      )}

      <div role="status">
        {searching && <p className="vg-quiet">{t`Recherche de l'atelier…`}</p>}
        {installing && (
          <p>
            {installing.name ? `${t`« ${installing.name} » :`} ` : ''}
            {installing.unpacking ? t`installation…` : t`transfert, ${megabytes(installing.received)} reçus…`}
          </p>
        )}
        {result && <p className="vg-ready">{result}</p>}
      </div>
      {problem && (
        <div className="vg-notice" role="alert">
          <p>{problem}</p>
        </div>
      )}

      {offered && (
        <ul className="workshop">
          {offered.map((campaign) => (
            <li key={campaign.id}>
              <div>
                <strong>{campaign.name}</strong>
                <br />
                <span className="vg-quiet">{gameName(campaign.game)}</span>
              </div>
              <button
                type="button"
                className="vg-button"
                aria-label={t`Installer ${campaign.name}`}
                disabled={busy}
                onClick={() => void install(() => installFromWorkshop(campaign))}
              >
                {table.campaigns.some((c) => c.id === campaign.id) ? t`Mettre à jour` : t`Installer`}
              </button>
            </li>
          ))}
          {offered.length === 0 && <li className="vg-quiet">{t`L'atelier n'a pas encore de campagne.`}</li>}
        </ul>
      )}
    </section>
  );
}
