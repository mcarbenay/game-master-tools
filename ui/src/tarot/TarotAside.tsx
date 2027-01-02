import { useState } from 'react';
import { HandCards } from '../tricks/HandCards';
import type { OwnHand } from '../tricks/types';
import type { Act } from '../tricks/useAct';
import { sorted, type TarotState } from './types';
import { t } from '../i18n';

interface Props {
  tarot: TarotState;
  hand: OwnHand;
  busy: boolean;
  act: Act;
}

/** The taker makes up their hand. With the dog closed, there is only the slam to think about. */
export function TarotAside({ tarot: { bid, dogSize }, hand, busy, act }: Props) {
  const [chosen, setChosen] = useState<string[]>([]);
  const [slam, setSlam] = useState(false);
  const wanted = bid === 'small' || bid === 'guard' ? dogSize : 0;
  const full = chosen.length === wanted;
  const touch = (card: string) => setChosen(chosen.includes(card) ? chosen.filter((one) => one !== card) : full ? chosen : [...chosen, card]);
  return (
    <>
      {wanted > 0 && <p>{t`Écarte ${wanted} cartes. Elles compteront pour toi.`}</p>}
      <HandCards cards={sorted(hand.cards)} open={wanted > 0 ? hand.playable : null} chosen={chosen} onTouch={touch} />
      <label className="vg-check">
        <input type="checkbox" checked={slam} onChange={(event) => setSlam(event.target.checked)} />
        <span>{t`Annoncer un chelem : faire tous les plis`}</span>
      </label>
      <button type="button" className="vg-button is-primary" disabled={!full || busy} onClick={() => void act('PutAsideTarot', chosen, slam)}>
        {full ? (wanted > 0 ? t`Écarter et jouer` : t`Jouer`) : t`Encore ${wanted - chosen.length} à écarter`}
      </button>
    </>
  );
}
