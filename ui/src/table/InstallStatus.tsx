import { t } from '../i18n';
import type { Install } from './useInstall';

const megabytes = (bytes: number) => t`${Math.round(bytes / 1_000_000)} Mo`;

export function InstallStatus({ install: { installing, result, problem } }: { install: Install }) {
  return (
    <>
      <div role="status">
        {installing && (
          <p>
            {installing.name ? `${t`« ${installing.name} » :`} ` : ''}
            {installing.unpacking ? t`installation…` : t`transfert, ${megabytes(installing.received)} reçus…`}
          </p>
        )}
        {!installing && result && <p className="vg-ready">{result}</p>}
      </div>
      {problem && (
        <div className="vg-notice" role="alert">
          <p>{problem}</p>
        </div>
      )}
    </>
  );
}
