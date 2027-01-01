import type { AmbianceLight } from './api';
import { t } from './i18n';

/** One colour, and up to two more that the lamps blend. */
export function LightColors({ light, onChange }: { light: AmbianceLight; onChange: (light: AmbianceLight) => void }) {
  const max = light.movement === 'orage' ? 2 : 3;
  const all = [light.color, light.color2, light.color3].filter((color) => color != null);
  const colors = all.slice(0, max);
  const change = ([color, color2, color3]: string[]) => onChange({ ...light, color, color2: color2 ?? null, color3: color3 ?? null });

  return (
    <>
      {colors.map((color, index) => {
        const name = index === 0 ? t`Couleur` : t`Couleur ${index + 1}`;
        return (
          <div key={index} className="light-color">
            <label>
              {name}
              <input type="color" value={color} onChange={(event) => change(all.with(index, event.target.value))} />
            </label>
            {index > 0 && (
              <button type="button" className="quiet" aria-label={t`Retirer ${name}`} onClick={() => change(all.toSpliced(index, 1))}>
                {t`Retirer`}
              </button>
            )}
          </div>
        );
      })}
      {colors.length < max && (
        <button type="button" className="add-color" onClick={() => change([...all, colors[colors.length - 1]])}>
          {t`Ajouter une couleur`}
        </button>
      )}
    </>
  );
}
