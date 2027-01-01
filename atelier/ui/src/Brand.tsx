import { t } from './i18n';

/** Given when the image is built, see tools/version.sh. */
export const version = import.meta.env.VITE_VERSION as string | undefined;

export function Brand() {
  return (
    <strong className="brand">
      <img className="emblem" src="/emblem.svg" alt="" />
      <img className="wordmark" src="/viginti.svg" alt="Viginti" />
      <span>{t`Atelier`}</span>
      {version && <small title={t`Version ${version}`}>{version}</small>}
    </strong>
  );
}
