import { GameFrame, type GameFrameProps } from '../games/GameFrame';
import { PlayingCard, SuitIcon, suitName } from '../games/PlayingCard';
import type { AskRoom } from '../people/useRoom';
import { PlayHand } from '../tricks/PlayHand';
import { SkipLink } from '../tricks/SkipLink';
import { Trick } from '../tricks/Trick';
import type { OwnHand } from '../tricks/types';
import { useAct } from '../tricks/useAct';
import { useTrick } from '../tricks/useTrick';
import { BeloteBid } from './BeloteBid';
import { BeloteScores } from './BeloteScores';
import { declarationLine, nameIn, resultLines, royalIn, sorted, teamName, type BeloteState } from './types';
import { t } from '../i18n';

interface Props extends GameFrameProps {
  belote: BeloteState;
  hand: OwnHand | null;
  ask: AskRoom;
}

export function BeloteScreen({ belote, hand, ask, ...frame }: Props) {
  const { me } = frame;
  const { seats, phase, turnId, takerId, trump, turnUp, round, step, winners, declarations } = belote;
  const { ready, cards, winnerId } = useTrick(belote);
  const { busy, act } = useAct(ask, step);

  const rank = seats.findIndex((seat) => seat.id === me.id);
  const mine = ready && turnId === me.id;
  const over = ready && phase === 'over';
  const finished = over && winners !== null;
  const royal = royalIn(belote, cards);

  const title = () => {
    if (finished) return t`${teamName(belote, winners)} gagnent la partie !`;
    if (over) return t`Donne terminée`;
    if (!ready || !turnId) return t`${nameIn(belote, winnerId!)} remporte le pli`;
    if (phase === 'bidding') return mine ? t`À toi de parler` : t`À ${nameIn(belote, turnId)} de parler`;
    return mine ? t`À toi de jouer` : t`À ${nameIn(belote, turnId)} de jouer`;
  };

  return (
    <GameFrame
      {...frame}
      title={t`Belote`}
      finished={finished}
      aside={
        <aside className="game-aside">
          <BeloteScores belote={belote} over={over} />
          {ready && declarations.map((one) => <p key={one.playerId + one.card}>{declarationLine(belote, one)}</p>)}
        </aside>
      }
    >
      <h1 role="status">{title()}</h1>
      <p className="game-line">
        {trump && takerId ? (
          <span>
            <SuitIcon suit={trump} /> {t`Atout ${suitName(trump)}, pris par ${nameIn(belote, takerId)}`}
          </span>
        ) : (
          <span>{phase === 'bidding' && (round === 1 ? t`Premier tour` : t`Deuxième tour`)}</span>
        )}
        {rank >= 0 && <span className="vg-quiet">{t`Tu joues avec ${seats[(rank + 2) % 4].name}`}</span>}
      </p>
      {over && resultLines(belote).map((line) => <p key={line}>{line}</p>)}
      {phase === 'bidding' && turnUp && (
        <div className="trick">
          <PlayingCard card={turnUp} />
        </div>
      )}
      {!over && phase !== 'bidding' && <Trick cards={cards} winnerId={winnerId} nameOf={(id) => nameIn(belote, id)} />}
      {royal && !over && <p className="game-said">{royal}</p>}
      {mine && phase === 'bidding' && <BeloteBid belote={belote} busy={busy} act={act} />}
      {hand && phase !== 'over' && (
        <PlayHand
          cards={sorted(hand.cards, trump)}
          playable={mine && phase === 'playing' && hand.step === step ? hand.playable : null}
          busy={busy}
          onPlay={(card) => void act('PlayBelote', card)}
        />
      )}
      {me.gameMaster && turnId && ready && !mine && <SkipLink name={nameIn(belote, turnId)} busy={busy} onSkip={() => void act('SkipBelote')} />}
      {over && (rank >= 0 || me.gameMaster) && (
        <button type="button" className="vg-button is-primary" disabled={busy} onClick={() => void act('DealBelote')}>
          {finished ? t`Rejouer` : t`Donne suivante`}
        </button>
      )}
    </GameFrame>
  );
}
