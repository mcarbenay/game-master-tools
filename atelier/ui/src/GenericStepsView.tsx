import { useSearchParams } from 'wouter';
import { SceneList } from './SceneList';
import { SceneSheet } from './SceneSheet';
import type { CampaignContent } from './useCampaignContent';
import { t } from './i18n';

/** Places and moments that fit in any session. */
export function GenericStepsView({ root, content }: { root: string; content: CampaignContent }) {
  const [search] = useSearchParams();
  const opened = content.scenes.entries.find(
    ({ document }) => document.id === search.get('scene') && document.sessionId === null,
  );
  return (
    <main className="columns">
      <section className="list" aria-label={t`Étapes génériques`}>
        <h1>{t`Étapes génériques`}</h1>
        <p className="quiet">
          {t`Toujours proposées au conteur, quelle que soit la session : l’auberge, le retour à la base, une route de nuit.`}
        </p>
        <SceneList root={root} content={content} sessionId={null} openedId={opened?.document.id ?? null} />
      </section>
      {opened && (
        <SceneSheet key={`${opened.document.id}:${opened.epoch}`} root={root} entry={opened} content={content} />
      )}
    </main>
  );
}
