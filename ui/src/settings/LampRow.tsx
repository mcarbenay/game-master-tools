import { useState } from 'react';
import type { Lamp, LightRole } from '../ambiance/types';
import type { Send } from '../ambiance/useRemote';
import { t } from '../i18n';

const roles: Record<LightRole, string> = { ambiance: t`Éclairage d'ambiance` };
const NONE = '';
const BY_SEGMENT = 'segments';

/** A lamp, lit by the colour of the scene, and what it is for: as a whole, or segment by segment. */
export function LampRow({ lamp, glow, send }: { lamp: Lamp; glow: string | null; send: Send }) {
  const { id, name, segments, uses, reachable } = lamp;
  const [split, setSplit] = useState(false);
  const bySegment = uses.some((use) => use.segment !== null) || (split && uses.length === 0);
  const whole = uses.find((use) => use.segment === null)?.role ?? NONE;

  const setWhole = (choice: string) => {
    setSplit(choice === BY_SEGMENT);
    // Segment by segment starts from the same light: then you remove the role of those you want to leave alone.
    void send(
      'SetLampUses',
      id,
      choice === BY_SEGMENT
        ? segments.map((segment) => ({ segment: segment.id, role: 'ambiance' }))
        : choice === NONE
          ? []
          : [{ segment: null, role: choice }],
    );
  };
  const setSegment = (segment: number, role: string) => {
    setSplit(true);
    const others = uses.filter((use) => use.segment !== null && use.segment !== segment);
    void send('SetLampUses', id, role === NONE ? others : [...others, { segment, role }]);
  };

  const options = (
    <>
      {Object.entries(roles).map(([role, label]) => (
        <option key={role} value={role}>
          {label}
        </option>
      ))}
      <option value={NONE}>{t`Aucun rôle`}</option>
    </>
  );
  const tryButton = (label: string, segment: number | null) => (
    <button
      type="button"
      className="vg-link"
      aria-label={t`Essayer ${label}`}
      disabled={!reachable}
      onClick={() => void send('TryLamp', id, segment)}
    >
      {t`Essayer`}
    </button>
  );

  return (
    <li>
      <i className="bulb" style={{ '--glow': reachable && uses.length > 0 ? glow : null } as React.CSSProperties} />
      <span className="lamp-name">
        <strong>{name}</strong>
        <span className="vg-quiet">
          <span className={reachable ? 'vg-ready' : 'vg-quiet'}>{reachable ? t`branchée` : t`ne répond pas`}</span> · {lamp.address}
        </span>
      </span>
      <select
        className="vg-input"
        aria-label={t`Rôle de ${name}`}
        value={bySegment ? BY_SEGMENT : whole}
        onChange={(event) => setWhole(event.target.value)}
      >
        {options}
        {(segments.length > 1 || bySegment) && <option value={BY_SEGMENT}>{t`Un rôle par segment`}</option>}
      </select>
      {tryButton(name, null)}
      <button type="button" className="vg-link" aria-label={t`Retirer ${name}`} onClick={() => void send('RemoveLamp', id)}>
        {t`Retirer`}
      </button>
      {bySegment && (
        <ul className="people segments">
          {segments.map((segment) => {
            const label = segment.name || t`Segment ${segment.id}`;
            return (
              <li key={segment.id}>
                <span>
                  {label} <span className="vg-quiet">{t`LED ${segment.start + 1} à ${segment.stop}`}</span>
                </span>
                {tryButton(label, segment.id)}
                <select
                  className="vg-input"
                  aria-label={t`Rôle de ${label}`}
                  value={uses.find((use) => use.segment === segment.id)?.role ?? NONE}
                  onChange={(event) => setSegment(segment.id, event.target.value)}
                >
                  {options}
                </select>
              </li>
            );
          })}
          {segments.length === 0 && <li className="vg-quiet">{t`Les segments reviendront avec la lampe.`}</li>}
        </ul>
      )}
    </li>
  );
}
