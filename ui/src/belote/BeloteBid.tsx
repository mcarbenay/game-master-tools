import { SuitIcon, suitName, suitOf } from '../games/PlayingCard';
import type { Act } from '../tricks/useAct';
import type { BeloteState } from './types';
import { t } from '../i18n';

interface Props {
  belote: BeloteState;
  busy: boolean;
  act: Act;
}

/** To take, or to leave it to the next one. */
export function BeloteBid({ belote: { round, turnUp }, busy, act }: Props) {
  const shown = suitOf(turnUp!);
  const suits = ['s', 'h', 'c', 'd'].filter((suit) => (suit === shown) === (round === 1));
  return (
    <div className="game-choices">
      {suits.map((suit) => (
        <button key={suit} type="button" className={`vg-button${round === 1 ? ' is-primary' : ''}`} disabled={busy} onClick={() => void act('TakeBelote', suit)}>
          <SuitIcon suit={suit} /> {t`Prendre à ${suitName(suit)}`}
        </button>
      ))}
      <button type="button" className="vg-button" disabled={busy} onClick={() => void act('PassBelote')}>
        {t`Passer`}
      </button>
    </div>
  );
}
