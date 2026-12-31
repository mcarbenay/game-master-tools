import type { Send } from '../ambiance/useRemote';
import type { RoomState, ScreenMode } from '../people/types';
import { t } from '../i18n';

const modes: { id: ScreenMode; label: string }[] = [
  { id: 'scene', label: t`Illustration` },
  { id: 'join', label: t`QR code` },
  { id: 'black', label: t`Noir` },
];

/** What the players see. The maps come later. */
export function MapZone({ room, send }: { room: RoomState; send: Send }) {
  return (
    <section className="zone-body" aria-labelledby="zone-title">
      <div className="zone-head">
        <h2 id="zone-title">{t`Table virtuelle`}</h2>
        <button type="button" className="vg-button" disabled>
          {t`Choisir une carte`}
        </button>
      </div>
      <div className="vg-map">
        {room.scene?.image ? (
          <img src={room.scene.image} alt={t`Illustration de la scène`} />
        ) : (
          <div className="vg-grid" />
        )}
      </div>
      <p className="vg-quiet">{t`Les cartes, les pièces à révéler et les pions arriveront ici.`}</p>
      <div className="scene-bar">
        <div className="stack-tight">
          <h3 className="label">{t`Écran des joueurs`}</h3>
          <div className="vg-segments" role="group" aria-label={t`Écran des joueurs`}>
            <button type="button" className="vg-button" disabled>
              {t`Carte`}
            </button>
            {modes.map((mode) => (
              <button
                key={mode.id}
                type="button"
                className="vg-button"
                aria-pressed={room.screen === mode.id}
                onClick={() => void send('SetScreen', mode.id)}
              >
                {mode.label}
              </button>
            ))}
          </div>
        </div>
        <fieldset className="stack-tight" disabled>
          <h3 className="label">{t`Aperçu sur cet écran`}</h3>
          <div className="vg-segments">
            <button type="button" className="vg-button">
              {t`MJ`}
            </button>
            <button type="button" className="vg-button">
              {t`Joueurs`}
            </button>
          </div>
        </fieldset>
      </div>
    </section>
  );
}
