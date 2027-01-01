import { language, LANGUAGES, rememberLanguage, t, type Language } from './i18n';
import { flushAll } from './stores';

export function LanguageChoice() {
  const choose = async (wanted: Language) => {
    rememberLanguage(wanted);
    await flushAll();
    window.location.reload();
  };
  return (
    <select
      className="language"
      aria-label={t`Langue`}
      value={language}
      onChange={(event) => void choose(event.target.value as Language)}
    >
      {Object.entries(LANGUAGES).map(([id, label]) => (
        <option key={id} value={id}>
          {label}
        </option>
      ))}
    </select>
  );
}
