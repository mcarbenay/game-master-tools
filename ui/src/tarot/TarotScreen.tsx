import { useState } from 'react';
import { GameFrame, type GameFrameProps } from '../games/GameFrame';
import { cardName, PlayingCard } from '../games/PlayingCard';
import type { AskRoom } from '../people/useRoom';
import { HandCards } from '../tricks/HandCards';
import { PlayHand } from '../tricks/PlayHand';
import { SkipLink } from '../tricks/SkipLink';
import { Trick } from '../tricks/Trick';
import type { OwnHand } from '../tricks/types';
import { useAct } from '../tricks/useAct';
import { useTrick } from '../tricks/useTrick';
import { TarotAside } from './TarotAside';
import { TarotSeats } from './TarotSeats';
import { BIDS, bidNames, championsOf, dealOf, nameIn, resultLines, sorted, type TarotState } from './types';
import { t } from '../i18n';

interface Props extends GameFrameProps {
  tarot: TarotState;
  hand: OwnHand | null;
  ask: AskRoom;
}

export function TarotScreen({ tarot, hand, ask, ...frame }: Props) {
  const { me } = frame;
  const { seats, phase, turnId, takerId, bid, called, dog, asideTrumps, slam, step, finished: ended, lastTrick } = tarot;
  const { ready, cards, winnerId } = useTrick(tarot);
  const { busy, act } = useAct(ask, step);
  const [handful, setHandful] = useState(false);

  const mine = ready && turnId === me.id;
  const over = ready && phase === 'over';
  const finished = over && ended;
  /** The cards of this very moment. */
  const own = mine && hand?.step === step ? hand : null;

  const title = () => {
    if (finished) return championsOf(tarot);
    if (over) return t`Donne terminée`;
    if (!ready || !turnId) return t`${nameIn(tarot, winnerId!)} remporte le pli`;
    if (phase === 'calling') return mine ? t`Appelle un roi` : t`${nameIn(tarot, turnId)} appelle un roi`;
    if (phase === 'discarding') return mine ? t`Prépare ton jeu` : t`${nameIn(tarot, turnId)} prépare son jeu`;
    if (phase === 'bidding') return mine ? t`À toi de parler` : t`À ${nameIn(tarot, turnId)} de parler`;
    return mine ? t`À toi de jouer` : t`À ${nameIn(tarot, turnId)} de jouer`;
  };

  return (
    <GameFrame {...frame} title={t`Tarot`} finished={finished} aside={<TarotSeats tarot={tarot} turnId={ready ? turnId : null} over={over} />}>
      <h1 role="status">{title()}</h1>
      <p className="game-line">
        <span>
          {takerId && phase !== 'bidding' && t`${bidNames[bid]} de ${nameIn(tarot, takerId)}`}
          {called && `, ${t`appel : ${cardName(called)}`}`}
        </span>
        <span className="vg-quiet">{dealOf(tarot)}</span>
      </p>
      {slam && !over && <p>{t`Chelem annoncé !`}</p>}
      {over && resultLines(tarot).map((line) => <p key={line}>{line}</p>)}
      {dog.length > 0 && !mine && (
        <>
          <p className="vg-quiet">{t`Le chien`}</p>
          <div className="trick">
            {sorted(dog).map((card) => (
              <PlayingCard key={card} card={card} />
            ))}
          </div>
        </>
      )}
      {asideTrumps.length > 0 && lastTrick.length === 0 && phase === 'playing' && <p>{t`Atouts écartés : ${asideTrumps.map(cardName).join(', ')}`}</p>}
      {(phase === 'playing' || phase === 'over') && !over && <Trick cards={cards} winnerId={winnerId} nameOf={(id) => nameIn(tarot, id)} />}
      {(lastTrick.length === 0 || !ready) &&
        seats
          .filter((seat) => seat.handful.length > 0)
          .map((seat) => (
            <div key={seat.id} className="game-handful">
              <p>{t`Poignée de ${seat.name}`}</p>
              <div>
                {sorted(seat.handful).map((card) => (
                  <PlayingCard key={card} card={card} />
                ))}
              </div>
            </div>
          ))}
      {mine && phase === 'bidding' && (
        <div className="game-choices">
          {BIDS.slice(1).map((one) => (
            <button
              key={one}
              type="button"
              className="vg-button"
              disabled={busy || BIDS.indexOf(one) <= BIDS.indexOf(bid)}
              onClick={() => void act('BidTarot', one)}
            >
              {bidNames[one]}
            </button>
          ))}
          <button type="button" className="vg-button" disabled={busy} onClick={() => void act('BidTarot', 'pass')}>
            {t`Passer`}
          </button>
        </div>
      )}
      {own && phase === 'calling' && (
        <HandCards cards={own.playable} open={own.playable} chosen={[]} onTouch={(card) => !busy && void act('CallTarot', card)} />
      )}
      {own && phase === 'discarding' ? (
        <TarotAside tarot={tarot} hand={own} busy={busy} act={act} />
      ) : (
        hand &&
        phase !== 'over' && (
          <PlayHand
            cards={sorted(hand.cards)}
            playable={own && phase === 'playing' ? own.playable : null}
            busy={busy}
            onPlay={(card) => void act('PlayTarot', card, handful && hand.handful > 0)}
          >
            {hand.handful > 0 && (
              <label className="vg-check">
                <input type="checkbox" checked={handful} onChange={(event) => setHandful(event.target.checked)} />
                <span>{t`Annoncer et montrer ma poignée (${hand.handful} points)`}</span>
              </label>
            )}
          </PlayHand>
        )
      )}
      {me.gameMaster && turnId && ready && !mine && <SkipLink name={nameIn(tarot, turnId)} busy={busy} onSkip={() => void act('SkipTarot')} />}
      {over && (me.gameMaster || seats.some((seat) => seat.id === me.id)) && (
        <button type="button" className="vg-button is-primary" disabled={busy} onClick={() => void act('DealTarot')}>
          {finished ? t`Rejouer` : t`Donne suivante`}
        </button>
      )}
    </GameFrame>
  );
}
