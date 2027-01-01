import { Slider } from '../ambiance/Slider';
import type { LightMovement, LightsState } from '../ambiance/types';
import type { Send } from '../ambiance/useRemote';
import { t } from '../i18n';

const movements: Record<LightMovement, string> = {
  fixed: t`Fixe`,
  candle: t`Bougie`,
  flames: t`Flammes`,
  storm: t`Orage`,
  breathing: t`Respiration`,
  water: t`Eau`,
};

/** The light of the scene, on the lamps of the table. */
export function LightPanel({ lights: { lamps, light, on, brightness }, send }: { lights: LightsState; send: Send }) {
  const lost = lamps.filter((lamp) => !lamp.reachable && lamp.uses.length > 0).map((lamp) => lamp.name);
  return (
    <div className="lights">
      <h2>{t`Lumière`}</h2>
      <div className="light">
        {on && light ? (
          <span className="light-now">
            {[light.color, light.color2, light.color3].map((color, index) => color && <i key={index} style={{ background: color }} />)}
            {movements[light.movement]}
          </span>
        ) : (
          <span className="vg-quiet">{on ? t`Celle d'avant la partie` : t`Éteinte`}</span>
        )}
        <button type="button" className="vg-button" onClick={() => void send('SwitchLights', !on)}>
          {on ? t`Éteindre` : t`Allumer`}
        </button>
      </div>
      {on && light && (
        <label className="master">
          {t`Luminosité`}
          <Slider label={t`Luminosité`} value={brightness} onChange={(value) => void send('SetLightBrightness', value)} />
        </label>
      )}
      {lost.length > 0 && <p className="vg-quiet">{t`Ne répond pas : ${lost.join(', ')}`}</p>}
    </div>
  );
}
