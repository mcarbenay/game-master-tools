import { useEffect, useState } from 'react';
import { assistant } from './assistant';
import { reasonOf } from './uploads';
import { useReading } from './useTeams';
import { locale, t } from './i18n';

const moment = new Intl.DateTimeFormat(locale, { dateStyle: 'long', timeStyle: 'short' });
const hour = new Intl.DateTimeFormat(locale, { timeStyle: 'short' });

/** Lets an assistant such as Claude in, through the port that is made for that. */
export function AssistantSettings() {
  const { value: state, loading, reload } = useReading(assistant.read, '');
  const [typed, setTyped] = useState<string | null>(null);
  const [code, setCode] = useState<{ code: string; expiresAt: string } | null>(null);
  const [problem, setProblem] = useState('');
  const accesses = state?.accesses.length ?? 0;

  // The code is typed on another page: what it opened shows on the way back, and the code is then of no use.
  useEffect(() => setCode(null), [accesses]);

  const run = async (action: () => Promise<unknown>) => {
    setProblem('');
    try {
      await action();
      reload();
    } catch (error) {
      setProblem(reasonOf(error));
    }
  };

  const address = typed ?? state?.address ?? '';
  const saved = address.trim() === (state?.address ?? '');

  return (
    <section className="panel">
      <h2>{t`Aide d’une IA`}</h2>
      <p>{t`Claude peut relire une campagne, chercher les incohérences et compléter les textes. Il écrit directement, et chaque changement s’annule dans la campagne.`}</p>
      {loading === 'failed' && !state && <p role="alert">{t`Le serveur ne répond pas.`}</p>}
      {state && (
        <>
          <form
            className="row address-form"
            onSubmit={(event) => {
              event.preventDefault();
              void run(async () => {
                await assistant.setAddress(address);
                setTyped(null);
                setCode(null);
              });
            }}
          >
            <label className="grow">
              {t`Adresse du port 5091 sur Internet`}
              <input type="url" value={address} placeholder="https://mcp.exemple.fr" onChange={(event) => setTyped(event.target.value)} />
            </label>
            <button disabled={saved}>{t`Enregistrer`}</button>
          </form>
          {!saved && accesses > 0 && <p>{t`Changer l’adresse ferme les accès déjà donnés.`}</p>}
          {!state.address && <p className="quiet">{t`Sans adresse, ce port ne répond à personne.`}</p>}
          {state.address && (
            <>
              <p>
                {t`Dans Claude, ajoute un connecteur personnalisé avec cette adresse :`} <code className="address">{state.address + state.path}</code>
              </p>
              <button onClick={() => void run(async () => setCode(await assistant.newCode()))}>{t`Donner un code d’accès`}</button>
              {code && (
                <p role="status">
                  <strong className="access-code">{code.code}</strong>{' '}
                  {t`À recopier sur la page ouverte par Claude. Il sert une fois, jusqu’à ${hour.format(new Date(code.expiresAt))}.`}
                </p>
              )}
            </>
          )}
          {accesses > 0 && (
            <>
              <h3>{t`Accès donnés`}</h3>
              <ul className="systems">
                {state.accesses.map((access) => (
                  <li key={access.id}>
                    <span>
                      <strong>{access.name}</strong>{' '}
                      <span className="quiet">{t`dernière visite le ${moment.format(new Date(access.lastUsedAt))}`}</span>
                    </span>
                    <button aria-label={t`Retirer l’accès de ${access.name}`} onClick={() => void run(() => assistant.close(access.id))}>
                      {t`Retirer`}
                    </button>
                  </li>
                ))}
              </ul>
            </>
          )}
        </>
      )}
      {problem && <p role="alert">{problem}</p>}
    </section>
  );
}
