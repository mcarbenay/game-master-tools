import type { MediaKind } from './api';
import { MEDIA_KINDS, mediaKinds } from './labels';

export function KindFilter({ kind, onChange }: { kind: MediaKind | null; onChange: (kind: MediaKind | null) => void }) {
  return (
    <div className="toolbar" role="group" aria-label="Type de fichier">
      <button aria-pressed={!kind} onClick={() => onChange(null)}>
        Tout
      </button>
      {mediaKinds.map((key) => (
        <button key={key} aria-pressed={kind === key} onClick={() => onChange(key)}>
          {MEDIA_KINDS[key].many}
        </button>
      ))}
    </div>
  );
}
