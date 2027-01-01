import { useEffect, useState } from 'react';
import { t } from '../i18n';
import { MediaPickers } from './Medias';

/** Time to read a few names of files. */
const PROBLEM_MS = 15_000;

interface Props {
  files: File[];
  onChange: (files: File[]) => void;
}

/** The pictures and the sounds of a character that does not exist yet. They are sent once it does. */
export function FirstMedias({ files, onChange }: Props) {
  return (
    <div className="medias">
      <p className="label">{t`Images et sons (facultatif)`}</p>
      {files.length > 0 && (
        <ul>
          {files.map((file, index) => (
            <li key={index} className="media">
              <span>{file.name}</span>
              <button
                type="button"
                className="vg-button"
                aria-label={t`Retirer ${file.name}`}
                onClick={() => onChange(files.filter((one) => one !== file))}
              >
                {t`Retirer`}
              </button>
            </li>
          ))}
        </ul>
      )}
      <MediaPickers sending={false} onFiles={(more) => onChange([...files, ...more])} />
    </div>
  );
}

/** Sends them one after the other, and keeps what went wrong to show it. */
export function useFirstMedias() {
  const [problem, setProblem] = useState('');
  useEffect(() => {
    if (!problem) return;
    const timer = window.setTimeout(() => setProblem(''), PROBLEM_MS);
    return () => window.clearTimeout(timer);
  }, [problem]);

  const sendAll = async (files: File[], add: (file: File) => Promise<unknown>) => {
    const refusals: string[] = [];
    for (const file of files) {
      try {
        await add(file);
      } catch (error) {
        refusals.push(`${file.name} : ${error instanceof Error ? error.message : ''}`);
      }
    }
    setProblem(refusals.join(' '));
  };
  return { problem, sendAll };
}
