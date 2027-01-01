import { useRef, useState } from 'react';
import { exchange, type WaitingImport } from './api';
import { reasonOf } from './uploads';
import { locale, plural, t } from './i18n';

const day = new Intl.DateTimeFormat(locale, { day: 'numeric', month: 'long', year: 'numeric' });

export function ImportCampaign() {
  const picker = useRef<HTMLInputElement>(null);
  const [busy, setBusy] = useState('');
  const [waiting, setWaiting] = useState<WaitingImport | null>(null);
  const [problem, setProblem] = useState('');

  const run = async (what: string, action: () => Promise<void>) => {
    setBusy(what);
    setProblem('');
    try {
      await action();
    } catch (error) {
      setProblem(t`Import impossible : ${reasonOf(error)}`);
    }
    setBusy('');
  };

  const accept = async (id: string, asCopy: boolean) => {
    const { campaignId } = await exchange.accept(id, asCopy);
    // A whole new page: what this one remembers of the replaced campaign is out of date.
    window.location.assign(`/campaigns/${campaignId}/lore`);
  };

  const receive = (file: File) =>
    run(t`Envoi du fichier…`, async () => {
      const received = await exchange.receive(file);
      if (received.existing) setWaiting(received);
      else await accept(received.id, false);
    });

  const cancel = () => {
    if (waiting) void exchange.cancel(waiting.id).catch(() => {});
    setWaiting(null);
    setProblem('');
  };

  const describe = ({ existing, exportedAt, sessions, lore, medias }: WaitingImport) => {
    const name = existing?.name;
    const exportedOn = day.format(new Date(exportedAt));
    return [
      t`« ${name} » est déjà dans cet atelier. Le fichier a été exporté le ${exportedOn} :`,
      [
        plural(sessions, t`${sessions} session`, t`${sessions} sessions`),
        plural(lore, t`${lore} fiche`, t`${lore} fiches`),
        plural(medias, t`${medias} média`, t`${medias} médias`),
      ].join(', ') + '.',
    ].join(' ');
  };

  return (
    <section className="exchange">
      <h2>{t`Importer une campagne`}</h2>
      {waiting ? (
        <div className="notice" role="alertdialog" aria-label={t`Campagne déjà présente`}>
          <p>
            {describe(waiting)}
          </p>
          <button disabled={busy !== ''} onClick={() => void run(t`Import…`, () => accept(waiting.id, false))}>
            {t`Remplacer la version d’ici`}
          </button>
          <button disabled={busy !== ''} onClick={() => void run(t`Import…`, () => accept(waiting.id, true))}>
            {t`Garder les deux`}
          </button>
          <button disabled={busy !== ''} onClick={cancel}>
            {t`Annuler`}
          </button>
          <p className="quiet">{t`Si tu remplaces, l’ancienne version reste dans la liste, avec la date de l’import dans son nom.`}</p>
        </div>
      ) : (
        <>
          <p>{t`Choisis un fichier .campagne exporté d’un atelier.`}</p>
          <button disabled={busy !== ''} onClick={() => picker.current?.click()}>
            {t`Choisir un fichier`}
          </button>
        </>
      )}
      <input
        ref={picker}
        type="file"
        hidden
        accept=".campagne"
        aria-label={t`Fichier de campagne`}
        onChange={(event) => {
          const file = event.target.files?.[0];
          event.target.value = '';
          if (file) void receive(file);
        }}
      />
      {busy && <p role="status">{busy}</p>}
      {problem && <p role="alert">{problem}</p>}
    </section>
  );
}
