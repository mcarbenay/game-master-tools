import { useState, type CSSProperties } from 'react';
import type { PokerSeat, PokerState } from './types';
import { t } from '../i18n';

interface Props {
  poker: PokerState;
  seat: PokerSeat;
  busy: boolean;
  act: (command: string, ...args: unknown[]) => Promise<void>;
}

/** What the player may do when their turn comes. */
export function PokerBets({ poker: { toCall, canRaise, minRaiseTo, maxRaiseTo, pot, bigBlind }, seat, busy, act }: Props) {
  const [raising, setRaising] = useState(false);
  const [to, setTo] = useState(minRaiseTo);
  const level = seat.bet + toCall;
  const choose = (chips: number) => setTo(Math.round(Math.min(maxRaiseTo, Math.max(minRaiseTo, chips))));
  const call = toCall === 0 ? t`Parole` : toCall === seat.stack ? t`Suivre à tapis : ${toCall}` : t`Suivre : ${toCall}`;
  const fill = maxRaiseTo > minRaiseTo ? ((to - minRaiseTo) / (maxRaiseTo - minRaiseTo)) * 100 : 100;

  if (raising) {
    return (
      <div className="poker-raise">
        <div className="poker-presets">
          <button type="button" className="vg-button" onClick={() => choose(minRaiseTo)}>{t`Minimum`}</button>
          <button type="button" className="vg-button" onClick={() => choose(level + (pot + toCall) / 2)}>{t`½ pot`}</button>
          <button type="button" className="vg-button" onClick={() => choose(level + pot + toCall)}>{t`Pot`}</button>
          <button type="button" className="vg-button" onClick={() => choose(maxRaiseTo)}>{t`Tapis`}</button>
        </div>
        <div className="poker-amount">
          <button type="button" className="vg-button is-icon" aria-label={t`Moins`} onClick={() => choose(to - bigBlind)}>
            −
          </button>
          <input
            type="range"
            className="vg-slider"
            aria-label={t`Mise`}
            min={minRaiseTo}
            max={maxRaiseTo}
            value={to}
            style={{ '--fill': `${fill}%` } as CSSProperties}
            onChange={(event) => choose(Number(event.target.value))}
          />
          <button type="button" className="vg-button is-icon" aria-label={t`Plus`} onClick={() => choose(to + bigBlind)}>
            +
          </button>
        </div>
        <button type="button" className="vg-button is-primary" disabled={busy} onClick={() => void act('RaisePoker', to)}>
          {to === maxRaiseTo ? t`Tapis : ${to}` : level === 0 ? t`Miser ${to}` : t`Relancer à ${to}`}
        </button>
        <button type="button" className="vg-link" onClick={() => setRaising(false)}>
          {t`Annuler`}
        </button>
      </div>
    );
  }

  return (
    <div className="poker-bets">
      {toCall > 0 && (
        <button type="button" className="vg-button" disabled={busy} onClick={() => void act('FoldPoker')}>
          {t`Se coucher`}
        </button>
      )}
      <button type="button" className="vg-button is-primary" disabled={busy} onClick={() => void act('CallPoker')}>
        {call}
      </button>
      {canRaise && (
        <button type="button" className="vg-button" disabled={busy} onClick={() => setRaising(true)}>
          {level === 0 ? t`Miser…` : t`Relancer…`}
        </button>
      )}
    </div>
  );
}
