import type { CSSProperties } from 'react';
import { DealerButton } from '../games/DealerButton';
import { PlayingCard } from '../games/PlayingCard';
import { statusOf } from './PokerSeats';
import { blindsOf, winsOf, type PokerState } from './types';
import { useBoard } from './useBoard';
import { t } from '../i18n';

interface Props {
  poker: PokerState;
  joinAddress: string;
  onClick: () => void;
}

/** The table seen from above: the board in the middle and everyone around, in the order of the turns. */
export function PokerCommonScreen({ poker, joinAddress, onClick }: Props) {
  const { dealerId, turnId, pot, wins, winnerId } = poker;
  const { board, ready, over, seats } = useBoard(poker);
  const winners = over ? wins.map((win) => win.playerId) : [];
  // At a showdown, the five cards of the best hand stand out.
  const best = over && wins[0].best.length > 0 ? wins.flatMap((win) => win.best) : null;
  const champion = over && seats.find((seat) => seat.id === winnerId);

  return (
    <main className="felt-screen vg vg-screen" onClick={onClick}>
      <div className="felt-cloth" />
      <section>
        {champion && <h1 className="vg-name">{t`${champion.name} gagne la partie !`}</h1>}
        <div className="poker-board">
          {[0, 1, 2, 3, 4].map((place) =>
            board[place] ? (
              <PlayingCard key={`${place} ${board[place]}`} card={board[place]} dim={best !== null && !best.includes(board[place])} />
            ) : (
              <span key={place} className="playing-card is-empty" />
            ),
          )}
        </div>
        <div className="felt-told" role="status">
          {over ? winsOf(poker).map((line) => <strong key={line}>{line}</strong>) : <strong>{t`Pot : ${pot}`}</strong>}
        </div>
        <p className="vg-quiet">{blindsOf(poker)}</p>
      </section>
      {seats.map((seat, rank) => {
        const angle = Math.PI / 2 + (rank * 2 * Math.PI) / seats.length;
        const style = { left: `${50 + 40.5 * Math.cos(angle)}%`, top: `${50 + 38.5 * Math.sin(angle)}%` } as CSSProperties;
        const state = winners.includes(seat.id) ? 'is-winner' : seat.playing ? '' : 'is-out';
        return (
          <article key={seat.id} className={`felt-seat ${state}`} style={style} aria-current={(ready && seat.id === turnId) || undefined}>
            {seat.playing && (
              <div className="poker-pair">
                {(seat.cards ?? [null, null]).map((card, index) => (
                  <PlayingCard key={index} card={card} dim={best !== null && card !== null && !best.includes(card)} />
                ))}
              </div>
            )}
            <div>
              <span className="felt-name">
                <span>{seat.name}</span> {seat.id === dealerId && <DealerButton />}
              </span>
              <strong>{seat.stack}</strong>
              <span className="felt-note">{[statusOf(seat), seat.bet > 0 && t`mise ${seat.bet}`].filter(Boolean).join(', ') || '\u00a0'}</span>
            </div>
          </article>
        );
      })}
      <p className="felt-address vg-quiet">{joinAddress.replace(/^http:\/\/|\/$/g, '')}</p>
    </main>
  );
}
