import { Link } from 'wouter';
import { thumbnailAddress, type Campaign } from './api';
import { Cover } from './Cover';
import type { CampaignMedias } from './useCampaignMedias';
import { t } from './i18n';

interface Props {
  campaign: Campaign;
  medias: CampaignMedias;
  root: string;
  onChange: (coverId: string | null) => void;
}

/** Chooses the cover among the images of the campaign. */
export function CoverPicker({ campaign, medias, root, onChange }: Props) {
  const images = medias.entries.map((entry) => entry.document).filter((media) => media.kind === 'image' && media.path);
  return (
    <section className="cover-picker" aria-labelledby="cover">
      <Cover campaign={campaign} />
      <div>
        <h2 id="cover">{t`Couverture`}</h2>
        <p className="quiet">
          {images.length > 0 ? t`Choisis une des images de la campagne.` : t`La campagne n’a pas encore d’image.`}{' '}
          <Link href={`${root}/media`} className="text-link">
            {t`Ajouter des images`}
          </Link>
        </p>
        {images.length > 0 && (
          <div className="cover-images">
            <button aria-pressed={!campaign.coverId} onClick={() => onChange(null)}>
              {t`Sans image`}
            </button>
            {images.map((image) => (
              <button
                key={image.id}
                aria-pressed={campaign.coverId === image.id}
                aria-label={image.name}
                title={image.name}
                onClick={() => onChange(image.id)}
              >
                <img src={thumbnailAddress(image.id)} alt="" loading="lazy" />
              </button>
            ))}
          </div>
        )}
      </div>
    </section>
  );
}
