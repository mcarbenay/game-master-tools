import type { ReactNode } from 'react';
import { thumbnailAddress, type Media } from './api';
import { MEDIA_KINDS } from './labels';
import { t } from './i18n';

interface Props {
  medias: Media[];
  openedId: string | null;
  onOpen: (id: string) => void;
  lastColumn: { title: string; cell: (media: Media) => ReactNode };
}

export function MediaTable({ medias, openedId, onOpen, lastColumn }: Props) {
  return (
    <table className="medias">
      <thead>
        <tr>
          <th>{t`Nom`}</th>
          <th>{t`Type`}</th>
          <th>{t`Mots-clés`}</th>
          <th>{lastColumn.title}</th>
        </tr>
      </thead>
      <tbody>
        {medias.map((media) => (
          <tr key={media.id} className={media.id === openedId ? 'opened' : undefined}>
            <td>
              <button className="media-name" aria-pressed={media.id === openedId} onClick={() => onOpen(media.id)}>
                {media.kind === 'image' && media.path ? (
                  <img src={thumbnailAddress(media.id)} alt="" loading="lazy" />
                ) : (
                  <span className="no-picture" aria-hidden="true">
                    {media.kind === 'image' ? '' : '♪'}
                  </span>
                )}
                <span>
                  {media.name.trim() || t`Sans nom`}
                  {!media.path && <span className="absent">{t`Fichier absent`}</span>}
                </span>
              </button>
            </td>
            <td>{MEDIA_KINDS[media.kind].one}</td>
            <td className="quiet">{media.tags.join(', ')}</td>
            <td>{lastColumn.cell(media)}</td>
          </tr>
        ))}
      </tbody>
    </table>
  );
}
