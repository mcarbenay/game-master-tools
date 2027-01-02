import { useEffect, useState } from 'react';
import { GameFrame, type GameFrameProps } from '../games/GameFrame';
import type { AskRoom } from '../people/useRoom';
import { PlayingCard } from '../games/PlayingCard';
import { PokerBets } from './PokerBets';
import { PokerSeats } from './PokerSeats';
import { blindsOf, rankNames, winsOf, type OwnCards, type PokerState } from './types';
import { useBoard } from './useBoard';
import { t } from '../i18n';

interface Props extends GameFrameProps {
  poker: PokerState;
  cards: OwnCards | null;
  ask: AskRoom;
}

/** The cards of this player, face down until they are touched: the neighbours are close. */
export function PokerScreen({ poker, cards, ask, ...frame }: Props) {
  const { me } = frame;
  const { dealerId, turnId, hand, pot, step, winnerId } = poker;
  const { board, ready, over, seats } = useBoard(poker);
  const [looking, setLooking] = useState(false);
  const [busy, setBusy] = useState(false);
  useEffect(() => setLooking(false), [hand]);

  const seat = seats.find((one) => one.id === me.id);
  const own = seat && cards?.hand === hand ? cards : null;
  const turn = seats.find((one) => one.id === turnId);
  const mine = turnId === me.id;
  const finished = over && winnerId !== null;

  const act = async (command: string, ...args: unknown[]) => {
    setBusy(true);
    await ask(command, step, ...args);
    setBusy(false);
  };

  const title = () => {
    if (finished) return t`${seats.find((one) => one.id === winnerId)!.name} gagne la partie !`;
    if (over) return t`Main terminée`;
    if (!ready || !turn) return t`Les cartes se retournent…`;
    return mine ? t`À toi de jouer` : t`À ${turn.name} de jouer`;
  };

  return (
    <GameFrame
      {...frame}
      title={t`Poker Texas Hold'em`}
      finished={finished}
      aside={<PokerSeats seats={seats} dealerId={dealerId} turnId={ready ? turnId : null} />}
    >
      <h1 role="status">{title()}</h1>
      {over && winsOf(poker).map((line) => <p key={line}>{line}</p>)}
      <div className="poker-board">
        {[0, 1, 2, 3, 4].map((place) => (board[place] ? <PlayingCard key={place} card={board[place]} /> : <span key={place} className="playing-card is-empty" />))}
      </div>
      <p className="game-line">
        <span>{t`Pot : ${pot}`}</span>
        <span className="vg-quiet">{blindsOf(poker)}</span>
      </p>
      {own && seat && (
        <button type="button" className={`poker-own${seat.folded ? ' is-folded' : ''}`} aria-pressed={looking} onClick={() => setLooking(!looking)}>
          {own.cards.map((card) => (
            <PlayingCard key={card} card={looking ? card : null} />
          ))}
          <span>
            {looking ? own.rank && ready && <strong>{rankNames[own.rank]}</strong> : t`Touche pour voir tes cartes`}
            <br />
            <span className="vg-quiet">{seat.folded ? t`Couché` : looking ? t`Touche pour les cacher` : ''}</span>
          </span>
        </button>
      )}
      {mine && ready && seat && <PokerBets key={step} poker={poker} seat={seat} busy={busy} act={act} />}
      {me.gameMaster && turn && !mine && ready && (
        <p>
          <button type="button" className="vg-link" disabled={busy} onClick={() => void act('SkipPoker')}>
            {t`${turn.name} ne répond pas ? Passer son tour`}
          </button>
        </p>
      )}
      {over && (seat || me.gameMaster) && (
        <button type="button" className="vg-button is-primary" disabled={busy} onClick={() => void act(finished ? 'PlayPokerAgain' : 'DealPoker')}>
          {finished ? t`Rejouer` : t`Main suivante`}
        </button>
      )}
      {over && seat?.playing && !seat.cards && (
        <button type="button" className="vg-button" disabled={busy} onClick={() => void act('ShowPoker')}>
          {t`Montrer mes cartes à tous`}
        </button>
      )}
    </GameFrame>
  );
}
