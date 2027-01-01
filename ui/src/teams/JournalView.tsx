import { useState } from 'react';
import { RollResult } from '../characters/RollResult';
import { locale, t } from '../i18n';
import { NoteForm } from './NoteForm';
import type { JournalLine } from './types';
import { useJournal } from './useJournal';

interface Props {
  address: string;
  version: number;
  /** Whose notes can be changed. */
  me?: string;
  /** Whether the notes of the others can be removed. */
  isGameMaster?: boolean;
  onChangeNote?: (id: string, text: string) => Promise<boolean>;
  onRemoveNote?: (id: string) => Promise<boolean>;
}

const day = new Intl.DateTimeFormat(locale, { weekday: 'long', day: 'numeric', month: 'long', year: 'numeric' });
const hour = new Intl.DateTimeFormat(locale, { timeStyle: 'short' });

/** Who did what, and when: the latest first. */
export function JournalView({ address, version, me, isGameMaster, onChangeNote, onRemoveNote }: Props) {
  const { page, problem, readMore } = useJournal(address, version);
  const lines = page?.lines ?? [];
  const [editing, setEditing] = useState<string | null>(null);

  return (
    <div className="journal">
      {problem && <p className="notice">{problem}</p>}
      {page && !problem && lines.length === 0 && <p className="vg-quiet">{t`Rien dans le journal pour l'instant.`}</p>}
      {lines.map((line, index) => {
        const date = day.format(new Date(line.at));
        const own = line.kind === 'note' && line.authorId === me;
        return (
          <div key={line.id} className="stack-tight">
            {(index === 0 || date !== day.format(new Date(lines[index - 1].at))) && <h4 className="label">{date}</h4>}
            {editing === line.id ? (
              <NoteForm
                initial={line.text}
                onCancel={() => setEditing(null)}
                onSave={async (text) => {
                  const saved = (await onChangeNote?.(line.id, text)) ?? false;
                  if (saved) setEditing(null);
                  return saved;
                }}
              />
            ) : (
              <div className={`journal-line is-${line.kind}`}>
                <time className="vg-quiet" dateTime={line.at}>
                  {hour.format(new Date(line.at))}
                </time>
                <Line line={line} />
                {line.kind === 'note' && (own || isGameMaster) && (
                  <span className="line-actions">
                    {own && onChangeNote && (
                      <button type="button" className="vg-link" onClick={() => setEditing(line.id)}>
                        {t`Modifier`}
                      </button>
                    )}
                    {onRemoveNote && <RemoveNote onRemove={() => void onRemoveNote(line.id)} />}
                  </span>
                )}
              </div>
            )}
          </div>
        );
      })}
      {page?.more && (
        <button type="button" className="vg-button" onClick={() => readMore()}>
          {t`Lire la suite`}
        </button>
      )}
    </div>
  );
}

function RemoveNote({ onRemove }: { onRemove: () => void }) {
  const [sure, setSure] = useState(false);
  return (
    <button type="button" className="vg-link" onClick={() => (sure ? onRemove() : setSure(true))}>
      {sure ? t`Oui, effacer` : t`Effacer`}
    </button>
  );
}

function Line({ line }: { line: JournalLine }) {
  const { kind, text, who, secret, session, present, reading, before, after } = line;
  switch (kind) {
    case 'game':
      return (
        <div>
          <strong>{session ? `${text}, ${session}` : text}</strong>
          {present && present.length > 0 && <div className="vg-quiet">{t`À table : ${present.join(', ')}`}</div>}
        </div>
      );
    case 'scene':
      return <div>{t`Scène « ${text} »`}</div>;
    case 'roll':
      return reading ? <RollResult {...reading} who={secret ? undefined : (who ?? undefined)} roll={text} /> : null;
    case 'gauge':
      return (
        <div>
          <strong>{who}</strong>, {text} : {before} → {after}
        </div>
      );
    case 'note':
      return (
        <div>
          <strong>{who}</strong>
          {secret && <span className="vg-quiet"> {t`(pour le MJ seul)`}</span>}
          <p className="note-text">{text}</p>
        </div>
      );
  }
}
