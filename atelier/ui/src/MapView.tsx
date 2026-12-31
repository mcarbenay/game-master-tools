import { useEffect, useState } from 'react';
import { Link, useLocation, useSearchParams } from 'wouter';
import type { CampaignContent } from './useCampaignContent';
import { useAttempt } from './feedback';
import { MapSheet } from './MapSheet';

export function MapView({ root, content }: { root: string; content: CampaignContent }) {
  const { maps, scenes, medias, lore } = content;
  const [search] = useSearchParams();
  const [, navigate] = useLocation();
  const [justCreated, setJustCreated] = useState('');
  const [failed, attempt] = useAttempt();

  const addressOf = (id: string) => `${root}/cartes?carte=${id}`;
  const sorted = [...maps.documents].sort((a, b) => a.name.localeCompare(b.name, 'fr', { numeric: true }));
  const opened = maps.entries.find((entry) => entry.document.id === search.get('carte'));
  const first = sorted[0]?.id;
  // The address always names the open map: renaming it may move it in the list.
  useEffect(() => {
    if (!opened && first) navigate(addressOf(first), { replace: true });
  });

  const create = () =>
    attempt(async () => {
      const map = await maps.store.create({ name: 'Nouvelle carte' });
      setJustCreated(map.id);
      navigate(addressOf(map.id));
    });

  return (
    <main className="wide">
      <nav className="map-tabs" aria-label="Cartes">
        <h1>Cartes</h1>
        {sorted.map((map) => (
          <Link key={map.id} href={addressOf(map.id)} aria-current={map === opened?.document ? 'true' : undefined}>
            {map.name.trim() || 'Sans nom'}
          </Link>
        ))}
        <button onClick={create}>Nouvelle carte</button>
      </nav>
      {failed && <p role="alert">Le serveur ne répond pas. Réessaie.</p>}
      {sorted.length === 0 && (
        <p>Une carte se dévoile pièce par pièce sur l’écran commun, avec les pions des joueurs et de leurs adversaires.</p>
      )}
      {opened && (
        <MapSheet
          key={`${opened.document.id}:${opened.epoch}`}
          entry={opened}
          store={maps.store}
          images={medias.entries.map((entry) => entry.document).filter((media) => media.kind === 'image')}
          characters={lore.documents.filter((entry) => entry.type === 'pnj').map((entry) => entry.name)}
          scenes={scenes.documents.filter((scene) => scene.mapId === opened.document.id)}
          root={root}
          isNew={opened.document.id === justCreated}
        />
      )}
    </main>
  );
}
