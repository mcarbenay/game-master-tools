import { useState } from 'react';
import { t } from '../i18n';
import { installFile, installFromWorkshop } from './api';
import type { InstallResult, TableStatus } from './types';

function resultText({ name, missing }: InstallResult) {
  const done = t`« ${name} » est sur la table.`;
  if (missing === 0) return done;
  return missing === 1
    ? `${done} ${t`Une image ou un son manquait dans le fichier.`}`
    : `${done} ${t`${missing} images ou sons manquaient dans le fichier.`}`;
}

/** Installs campaigns, and says how far it is. One at a time, whichever screen asked for it. */
export function useInstall({ installing }: TableStatus) {
  const [result, setResult] = useState('');
  const [problem, setProblem] = useState('');

  const run = async (start: Promise<InstallResult>) => {
    setResult('');
    setProblem('');
    try {
      setResult(resultText(await start));
    } catch (error) {
      setProblem(error instanceof Error ? error.message : t`L'installation n'a pas abouti.`);
    }
  };

  return {
    busy: installing !== null,
    installing,
    result,
    problem,
    fromFile: (file: File) => run(installFile(file)),
    fromWorkshop: (campaign: { id: string; name: string }) => run(installFromWorkshop(campaign)),
  };
}

export type Install = ReturnType<typeof useInstall>;
