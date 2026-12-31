import { useState } from 'react';
import { Link } from 'wouter';
import type { Ambiance, GameMap, Media, MediaKind, Scene } from './api';
import { soundsOf } from './ambianceSounds';
import { useAttempt } from './feedback';
import { KindFilter } from './KindFilter';
import { MediaSheet } from './MediaSheet';
import { MediaTable } from './MediaTable';
import { UploadZone } from './UploadZone';
import type { CampaignMedias } from './useCampaignMedias';

interface Props {
  root: string;
  medias: CampaignMedias;
  ambiances: Ambiance[];
  scenes: Scene[];
  maps: GameMap[];
}

export function CampaignMediaView({ root, medias, ambiances, scenes, maps }: Props) {
  const [kind, setKind] = useState<MediaKind | null>(null);
  const [openedId, setOpenedId] = useState<string | null>(null);
  const [failed, attempt] = useAttempt();

  const usersOf = (media: Media) => [
    ...ambiances.filter((ambiance) => soundsOf(ambiance).has(media.id)),
    ...scenes.filter((scene) => scene.imageId === media.id),
    ...maps.filter((map) => map.imageId === media.id),
  ];
  const visible = medias.entries
    .map((entry) => entry.document)
    .filter((media) => !kind || media.kind === kind)
    .sort((a, b) => a.name.localeCompare(b.name, 'fr', { numeric: true }));
  const opened = medias.entries.find((entry) => entry.document.id === openedId);
  const openedUsers = opened ? usersOf(opened.document) : [];

  return (
    <main className="columns">
      <section className="wide" aria-label="Images et sons de la campagne">
        <h1>Images et sons</h1>
        <UploadZone onStored={medias.add} />
        <KindFilter kind={kind} onChange={setKind} />
        {medias.entries.length === 0 ? (
          <p>
            Aucun fichier pour l’instant. Ajoutes-en ici, ou choisis-en dans la{' '}
            <Link href={`${root}/bibliotheque`} className="text-link">
              bibliothèque commune
            </Link>
            .
          </p>
        ) : (
          <MediaTable
            medias={visible}
            openedId={openedId}
            onOpen={setOpenedId}
            lastColumn={{ title: 'Utilisé dans', cell: (media) => usersOf(media).map((user) => user.name).join(', ') }}
          />
        )}
      </section>
      {opened && (
        <MediaSheet key={`${opened.document.id}:${opened.epoch}`} entry={opened} onClose={() => setOpenedId(null)}>
          {openedUsers.length > 0 ? (
            <p className="quiet">Utilisé dans {openedUsers.map((user) => user.name).join(', ')}.</p>
          ) : (
            <button className="start" onClick={() => attempt(() => medias.remove(opened.document.id))}>
              Retirer de la campagne
            </button>
          )}
          <p className="quiet">Le fichier reste toujours dans la bibliothèque commune.</p>
          {failed && <p role="alert">Le serveur ne répond pas. Réessaie.</p>}
        </MediaSheet>
      )}
    </main>
  );
}
