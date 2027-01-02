import { useRef, useState, type FormEvent } from 'react';
import type { Send } from '../ambiance/useRemote';
import { call } from '../table/api';
import type { ExtraPackage, ExtrasState } from './types';
import { t } from '../i18n';

/** Games that are not part of Viginti: installed from a file, or tried from the computer where they are written. */
export function ExtraSettings({ extras, send }: { extras: ExtrasState; send: Send }) {
  const picker = useRef<HTMLInputElement>(null);
  const [installing, setInstalling] = useState(false);
  const [result, setResult] = useState('');
  const [problem, setProblem] = useState('');
  const [address, setAddress] = useState(extras.address ?? '');

  const install = async (file: File) => {
    setInstalling(true);
    setResult('');
    setProblem('');
    try {
      const { name, hidden } = await call<{ name: string; hidden: boolean }>('/extras', { method: 'POST', body: file });
      setResult(
        hidden
          ? t`« ${name} » est sur la table. Ses jeux privés n'apparaissent qu'avec le code du contenu privé.`
          : t`« ${name} » est sur la table.`,
      );
    } catch (error) {
      setProblem(error instanceof Error ? error.message : t`L'installation n'a pas abouti.`);
    }
    setInstalling(false);
  };

  const connect = (event: FormEvent) => {
    event.preventDefault();
    void send('SetExtrasAddress', address);
  };

  const disconnect = async () => {
    if (await send('SetExtrasAddress', '')) setAddress('');
  };

  return (
    <section aria-labelledby="extras">
      <h2 id="extras">{t`Jeux ajoutés`}</h2>
      <p className="vg-quiet">
        {t`Un fichier de jeux contient un programme, que la table fait tourner. N'installe que les tiens, ou ceux de quelqu'un de confiance.`}
      </p>
      {extras.packages.length > 0 && (
        <ul className="people">
          {extras.packages.map((one) => (
            <PackageRow key={one.id} one={one} send={send} />
          ))}
        </ul>
      )}
      <div>
        <button type="button" className="vg-button" disabled={installing} onClick={() => picker.current?.click()}>
          {installing ? t`Installation…` : t`Installer un fichier de jeux`}
        </button>
      </div>
      {/* No "accept": tablets do not know .vgames and would grey the file out. */}
      <input
        ref={picker}
        type="file"
        hidden
        aria-label={t`Fichier de jeux`}
        onChange={(event) => {
          const file = event.target.files?.[0];
          event.target.value = '';
          if (file) void install(file);
        }}
      />
      <div role="status">{result && <p className="vg-ready">{result}</p>}</div>
      {problem && (
        <div className="vg-notice" role="alert">
          <p>{problem}</p>
        </div>
      )}
      <details>
        <summary>{t`Essayer des jeux depuis un ordinateur`}</summary>
        <form className="extra-address" onSubmit={connect}>
          <label className="vg-field">
            {t`Adresse du serveur de jeux`}
            <input
              className="vg-input"
              required
              inputMode="url"
              autoCapitalize="off"
              autoCorrect="off"
              placeholder="192.168.1.20:5095"
              value={address}
              onChange={(event) => setAddress(event.target.value)}
            />
          </label>
          <div className="campaign-actions">
            <button type="submit" className="vg-button">
              {t`Se connecter`}
            </button>
            {extras.address && (
              <button type="button" className="vg-button" onClick={() => void disconnect()}>
                {t`Oublier cette adresse`}
              </button>
            )}
          </div>
        </form>
      </details>
    </section>
  );
}

function PackageRow({ one, send }: { one: ExtraPackage; send: Send }) {
  const [removing, setRemoving] = useState(false);
  const { id, name, version, remote, games } = one;
  return (
    <li>
      <div>
        <strong>{name}</strong> {version && <span className="vg-quiet">{version}</span>}
        <br />
        <span className="vg-quiet">
          {games.map((game) => game.name).join(', ')}
          {remote && ` ${t`(depuis l'ordinateur)`}`}
        </span>
      </div>
      {!remote &&
        (removing ? (
          <>
            <button type="button" className="vg-button is-danger" onClick={() => void send('RemoveExtras', id)}>
              {t`Retirer ces jeux`}
            </button>
            <button type="button" className="vg-link" onClick={() => setRemoving(false)}>
              {t`Annuler`}
            </button>
          </>
        ) : (
          <button type="button" className="vg-button" aria-label={t`Retirer ${name}`} onClick={() => setRemoving(true)}>
            {t`Retirer`}
          </button>
        ))}
    </li>
  );
}
