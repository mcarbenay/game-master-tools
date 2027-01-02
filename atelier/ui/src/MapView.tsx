import { useEffect, useRef, useState } from 'react';
import { Link, useLocation, useSearchParams } from 'wouter';
import { importMap } from './api';
import type { CampaignContent } from './useCampaignContent';
import { useAttempt } from './feedback';
import { MapSheet } from './MapSheet';
import { reasonOf } from './uploads';
import { locale, t } from './i18n';

export function MapView({ campaignId, root, content }: { campaignId: string; root: string; content: CampaignContent }) {
  const { maps, mapItems, scenes, medias, lore } = content;
  const [search] = useSearchParams();
  const [, navigate] = useLocation();
  const [justCreated, setJustCreated] = useState('');
  const [failed, attempt] = useAttempt();
  const picker = useRef<HTMLInputElement>(null);
  const [importing, setImporting] = useState(false);
  const [problem, setProblem] = useState('');

  const addressOf = (id: string) => `${root}/maps?map=${id}`;
  const sorted = [...maps.documents].sort((a, b) => a.name.localeCompare(b.name, locale, { numeric: true }));
  const opened = maps.entries.find((entry) => entry.document.id === search.get('map'));
  const first = sorted[0]?.id;
  // The address always names the open map: renaming it may move it in the list.
  useEffect(() => {
    if (!opened && first) navigate(addressOf(first), { replace: true });
  });

  const create = () =>
    attempt(async () => {
      const map = await maps.store.create({ name: t`Nouvelle carte` });
      setJustCreated(map.id);
      navigate(addressOf(map.id));
    });

  const receive = async (file: File) => {
    setImporting(true);
    setProblem('');
    try {
      const map = await importMap(campaignId, file);
      await medias.refresh();
      maps.store.absorb([map]);
      navigate(addressOf(map.id));
    } catch (error) {
      setProblem(t`Import impossible : ${reasonOf(error)}`);
    }
    setImporting(false);
  };

  return (
    <main className="wide">
      <nav className="map-tabs" aria-label={t`Cartes`}>
        <h1>{t`Cartes`}</h1>
        {sorted.map((map) => (
          <Link key={map.id} href={addressOf(map.id)} aria-current={map === opened?.document ? 'true' : undefined}>
            {map.name.trim() || t`Sans nom`}
          </Link>
        ))}
        <button onClick={create}>{t`Nouvelle carte`}</button>
        <button
          disabled={importing}
          title={t`Un fichier Universal VTT (.dd2vtt, .df2vtt ou .uvtt), comme ceux de Dungeondraft.`}
          onClick={() => picker.current?.click()}
        >
          {t`Importer une carte`}
        </button>
      </nav>
      <input
        ref={picker}
        type="file"
        hidden
        accept=".dd2vtt,.df2vtt,.uvtt"
        aria-label={t`Fichier de carte`}
        onChange={(event) => {
          const file = event.target.files?.[0];
          event.target.value = '';
          if (file) void receive(file);
        }}
      />
      {importing && <p role="status">{t`Import…`}</p>}
      {problem && <p role="alert">{problem}</p>}
      {failed && <p role="alert">{t`Le serveur ne répond pas. Réessaie.`}</p>}
      {sorted.length === 0 && (
        <p>{t`Une carte se dévoile pièce par pièce sur l’écran commun, avec les pions des joueurs et de leurs adversaires.`}</p>
      )}
      {opened && (
        <MapSheet
          key={`${opened.document.id}:${opened.epoch}`}
          entry={opened}
          store={maps.store}
          medias={medias}
          characters={lore.documents.filter((entry) => entry.type === 'pnj')}
          items={mapItems.entries}
          itemStore={mapItems.store}
          scenes={scenes.documents.filter((scene) => scene.mapId === opened.document.id)}
          root={root}
          isNew={opened.document.id === justCreated}
        />
      )}
    </main>
  );
}
