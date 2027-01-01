import { t } from './i18n';
export function Brand() {
  return (
    <strong className="brand">
      <img className="emblem" src="/emblem.svg" alt="" />
      <img className="wordmark" src="/viginti.svg" alt="Viginti" />
      <span>{t`Atelier`}</span>
    </strong>
  );
}
