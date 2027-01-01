import { useState } from 'react';
import { fileAddress, type Campaign } from './api';
import { useSystems } from './useSystems';

/** How many cloths style.css has for the books without an image. */
const CLOTHS = 5;

/** Always the same for a campaign. */
const clothOf = (id: string) => [...id].reduce((sum, letter) => sum + letter.charCodeAt(0), 0) % CLOTHS;

/** A campaign as a book: its image, or a plain cloth. */
export function Cover({ campaign }: { campaign: Campaign }) {
  const { nameOf } = useSystems();
  const { coverId } = campaign;
  const [unreadable, setUnreadable] = useState<string | null>(null);
  const pictured = coverId && coverId !== unreadable;
  return (
    <span className={pictured ? 'cover' : 'cover cloth'} data-cloth={clothOf(campaign.id)}>
      {pictured && <img src={fileAddress(coverId)} alt="" onError={() => setUnreadable(coverId)} />}
      <strong>{campaign.name.replace(/ (?=[?!:;»])/g, '\u00a0')}</strong>
      <span>{nameOf(campaign.game)}</span>
    </span>
  );
}
