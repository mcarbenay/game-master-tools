import { useState } from 'react';
import type { Send } from '../ambiance/useRemote';
import { say } from '../characters/useSystem';
import { gameName, type InstalledCampaign } from './types';
import { locale, t } from '../i18n';

const day = new Intl.DateTimeFormat(locale, { day: 'numeric', month: 'long', year: 'numeric' });

export function CampaignCard({ campaign, send }: { campaign: InstalledCampaign; send: Send }) {
  const [unfolded, setUnfolded] = useState(false);
  const [confirming, setConfirming] = useState(false);
  const { id, name, sessions } = campaign;
  const next = sessions.find((s) => s.id === campaign.lastSessionId) ?? sessions[0] ?? null;
  const others = sessions.filter((s) => s !== next);

  return (
    <article className="campaign" aria-label={name}>
      <h3>{name}</h3>
      <p className="vg-quiet">
        {t`${campaign.system ? say(campaign.system) : gameName(campaign.game)}, version du ${day.format(new Date(campaign.exportedAt))}`}
      </p>
      <div className="campaign-actions">
        <button
          type="button"
          className="vg-button is-primary"
          onClick={() => void send('Launch', id, next?.id ?? null)}
        >
          {next ? t`Lancer « ${next.name} »` : t`Lancer`}
        </button>
        <button type="button" className="vg-link" aria-expanded={unfolded} onClick={() => setUnfolded(!unfolded)}>
          {unfolded ? t`Masquer` : others.length > 0 ? t`Autres sessions` : t`Options`}
        </button>
      </div>
      {unfolded && (
        <div className="campaign-actions">
          {others.map((session) => (
            <button
              key={session.id}
              type="button"
              className="vg-button"
              onClick={() => void send('Launch', id, session.id)}
            >
              {session.name}
            </button>
          ))}
          <button
            type="button"
            className="vg-button is-danger"
            onClick={() => (confirming ? void send('DeleteCampaign', id) : setConfirming(true))}
          >
            {confirming ? t`Oui, retirer « ${name} » et son avancement` : t`Retirer de la table`}
          </button>
        </div>
      )}
    </article>
  );
}
