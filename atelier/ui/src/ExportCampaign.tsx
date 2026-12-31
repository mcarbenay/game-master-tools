import { useState } from 'react';
import { exchange, type Campaign, type Media } from './api';
import { flushAll, hasUnsavedWork } from './stores';
import { fileSize } from './text';
import { plural, t } from './i18n';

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

  const size = fileSize(present.reduce((total, media) => total + media.size, 0));
  return (
    <section className="exchange">
      <h2>{t`Exporter`}</h2>
      <p>
        {t`Un seul fichier avec les textes, les cartes, les images et les sons, environ ${size}. Il s’importe dans un autre atelier, et sert aussi de sauvegarde.`}
      </p>
      {missing > 0 && (
        <p>
          {plural(
            missing,
            t`Un média n’est plus dans la bibliothèque et manquera dans le fichier.`,
            t`${missing} médias ne sont plus dans la bibliothèque et manqueront dans le fichier.`,
          )}
        </p>
      )}
      <button onClick={() => void download()}>{t`Exporter la campagne`}</button>
      {unsaved && <p role="alert">{t`Des changements ne sont pas encore enregistrés. Règle-les, puis réessaie.`}</p>}
    </section>
  );
}
