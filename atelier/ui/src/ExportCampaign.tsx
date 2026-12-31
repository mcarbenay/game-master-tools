import { useState } from 'react';
import { exchange, type Campaign, type Media } from './api';
import { flushAll, hasUnsavedWork } from './stores';
import { fileSize } from './text';

export function ExportCampaign({ campaign, medias }: { campaign: Campaign; medias: Media[] }) {
  const [unsaved, setUnsaved] = useState(false);
  const present = medias.filter((media) => media.path);
  const missing = medias.length - present.length;

  const download = async () => {
    // The server writes the file from what it has: the last words typed must be there.
    await flushAll();
    setUnsaved(hasUnsavedWork());
    if (hasUnsavedWork()) return;
    const link = document.createElement('a');
    link.href = exchange.exportAddress(campaign.id);
    link.download = '';
    link.click();
  };

  return (
    <section className="exchange">
      <h2>Exporter</h2>
      <p>
        Un seul fichier avec les textes, les cartes, les images et les sons, environ{' '}
        {fileSize(present.reduce((total, media) => total + media.size, 0))}. Il s’importe dans un autre atelier, et sert aussi
        de sauvegarde.
      </p>
      {missing > 0 && (
        <p>
          {missing === 1 ? 'Un média n’est plus dans la bibliothèque et manquera' : `${missing} médias ne sont plus dans la bibliothèque et manqueront`}{' '}
          dans le fichier.
        </p>
      )}
      <button onClick={() => void download()}>Exporter la campagne</button>
      {unsaved && <p role="alert">Des changements ne sont pas encore enregistrés. Règle-les, puis réessaie.</p>}
    </section>
  );
}
