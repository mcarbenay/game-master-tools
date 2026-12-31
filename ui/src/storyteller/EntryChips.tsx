import type { LoreEntry } from '../table/types';

export function EntryChips({ entries, onEntry }: { entries: LoreEntry[]; onEntry: (id: string) => void }) {
  if (entries.length === 0) return null;
  return (
    <div className="stack-tight">
      <h4 className="label">Fiches utiles ici</h4>
      <div className="vg-group">
        {entries.map((entry) => (
          <button key={entry.id} type="button" className="vg-chip" onClick={() => onEntry(entry.id)}>
            {entry.name}
          </button>
        ))}
      </div>
    </div>
  );
}
