import { useRef, useState } from 'react';
import { systems as server, type GameSystem } from './api';
import { reasonOf } from './uploads';
import { readSystems, useSystems } from './useSystems';
import { language, t } from './i18n';

/** The packs: written elsewhere as files, they are only imported, downloaded and removed here. */
export function GameSystems() {
  const picker = useRef<HTMLInputElement>(null);
  const { systems } = useSystems();
  const [busy, setBusy] = useState(false);
  const [done, setDone] = useState('');
  const [problem, setProblem] = useState('');

  const run = async (action: () => Promise<string>) => {
    setBusy(true);
    setDone('');
    setProblem('');
    try {
      const message = await action();
      await readSystems();
      setDone(message);
    } catch (error) {
      setProblem(reasonOf(error));
    }
    setBusy(false);
  };

  const receive = (file: File) =>
    run(async () => {
      const { name, version } = await server.import(file);
      return t`${name[language]}, version ${version}, est prêt.`;
    });

  const remove = ({ id, name, replaces }: GameSystem) =>
    run(async () => {
      await server.remove(id);
      return replaces ? t`${name[language]} : la version de Viginti est de retour.` : t`${name[language]} est retiré.`;
    });

  return (
    <section className="panel">
      <h2>{t`Systèmes de jeu`}</h2>
      <p>{t`Un pack décrit les caractéristiques, les jauges et les dés d’un jeu. Il part avec la campagne vers la table.`}</p>
      <ul className="systems">
        {systems.map((system) => (
          <li key={system.id}>
            <span>
              <strong>{system.name[language]}</strong>{' '}
              <span className="quiet">
                {system.builtIn ? t`version ${system.version}, fourni avec Viginti` : t`version ${system.version}, importé`}
              </span>
            </span>
            <a href={server.fileAddress(system.id)} download className="button" aria-label={t`Télécharger le pack ${system.name[language]}`}>
              {t`Télécharger`}
            </a>
            {!system.builtIn && (system.replaces || system.campaigns === 0) && (
              <button disabled={busy} aria-label={t`Retirer le pack ${system.name[language]}`} onClick={() => void remove(system)}>
                {t`Retirer`}
              </button>
            )}
          </li>
        ))}
      </ul>
      <button disabled={busy} onClick={() => picker.current?.click()}>
        {t`Importer un pack`}
      </button>
      <input
        ref={picker}
        type="file"
        hidden
        accept=".json"
        aria-label={t`Fichier du pack`}
        onChange={(event) => {
          const file = event.target.files?.[0];
          event.target.value = '';
          if (file) void receive(file);
        }}
      />
      {done && <p role="status">{done}</p>}
      {problem && <p role="alert">{problem}</p>}
    </section>
  );
}
