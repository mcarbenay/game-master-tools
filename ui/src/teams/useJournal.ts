import { useEffect, useState } from 'react';
import { t } from '../i18n';
import type { JournalPage } from './types';

const STEP = 200;

/** Reads the latest lines of a journal, and again each time its version changes. */
export function useJournal(address: string, version: number) {
  const [count, setCount] = useState(STEP);
  const [page, setPage] = useState<JournalPage | null>(null);
  const [problem, setProblem] = useState('');

  useEffect(() => {
    let left = false;
    const read = async () => {
      try {
        const answer = await fetch(`${address}?count=${count}`);
        if (!answer.ok) throw new Error();
        const next = (await answer.json()) as JournalPage;
        if (left) return;
        setPage(next);
        setProblem('');
      } catch {
        if (!left) setProblem(t`Le journal n'arrive pas. Vérifie le Wi-Fi.`);
      }
    };
    void read();
    return () => {
      left = true;
    };
  }, [address, version, count]);

  return { page, problem, readMore: () => setCount((known) => known + STEP) };
}
