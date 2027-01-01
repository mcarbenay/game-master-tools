import { AssistantSettings } from './AssistantSettings';
import { version } from './Brand';
import { GameSystems } from './GameSystems';
import { LanguageChoice } from './LanguageChoice';
import { TopBar } from './TopBar';
import { t } from './i18n';

/** What is set once for the whole workshop. */
export function SettingsPage() {
  return (
    <>
      <TopBar place="settings" />
      <main className="home">
        <div className="page-head">
          <h1>{t`Configuration`}</h1>
        </div>
        <GameSystems />
        <AssistantSettings />
        <section className="panel">
          <h2>{t`Langue`}</h2>
          <p>{t`Elle ne change que dans ce navigateur.`}</p>
          <LanguageChoice />
        </section>
        {version && <p className="quiet">{t`Version ${version}`}</p>}
      </main>
    </>
  );
}
