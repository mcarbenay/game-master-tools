import { useEffect, useMemo, useState } from 'react';
import { readTexts } from '../table/api';
import type { CampaignTexts, InstalledCampaign, LoreEntry, SceneTexts } from '../table/types';
import { mentionedIds } from './mentions';
import { t } from '../i18n';

export const linesOf = (text: string) => text.split('\n').filter((line) => line.trim());

/**
 * What the workshop wrote for the game being played.
 * @param sceneIds Where the game may be, the likeliest first: a general ambiance is not a scene of the campaign.
 */
export function useCampaignTexts(
  campaign: InstalledCampaign | null,
  connected: boolean,
  ...sceneIds: (string | null | undefined)[]
) {
  const [content, setContent] = useState<CampaignTexts | null>(null);
  const [problem, setProblem] = useState('');

  // Read again when the campaign is installed again, and after a lost connection.
  const version = campaign && `${campaign.id} ${campaign.exportedAt}`;
  useEffect(() => {
    if (!version || !connected) return;
    let left = false;
    readTexts().then(
      (read) => {
        if (left) return;
        setContent(read);
        setProblem('');
      },
      (error: Error) => !left && setProblem(error.message),
    );
    return () => {
      left = true;
    };
  }, [version, connected]);

  const lore = useMemo(() => new Map(content?.lore.map((entry) => [entry.id, entry])), [content]);
  const entriesOf = (scene: SceneTexts): LoreEntry[] =>
    [...new Set([...mentionedIds(scene.text), ...(scene.loreIds ?? [])])].flatMap((id) => lore.get(id) ?? []);

  const scene = sceneIds.map((id) => content?.scenes.find((s) => s.id === id)).find(Boolean);
  const here = scene ? entriesOf(scene) : [];
  const people = here.filter((entry) => entry.type === 'pnj').map((entry) => entry.name);

  return {
    content,
    problem,
    lore,
    entriesOf,
    /** The entries of the scene being played. */
    here,
    summary: people.length > 0 ? t`Ici : ${people.join(', ')}` : t`Aucun PNJ prévu ici`,
  };
}

export type CampaignTextsView = ReturnType<typeof useCampaignTexts>;
