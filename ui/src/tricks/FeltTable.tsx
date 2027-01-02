import type { CSSProperties, ReactNode } from 'react';
import { DealerButton } from '../games/DealerButton';
import { PlayingCard } from '../games/PlayingCard';
import type { PlayedCard } from './types';

export interface FeltSeat {
  id: string;
  name: string;
  score?: number;
  /** What this player has said or done. */
  note: string;
}

interface Props {
  seats: FeltSeat[];
  dealerId: string;
  turnId: string | null;
  cards: PlayedCard[];
  winnerId: string | null;
  joinAddress: string;
  onClick: () => void;
  /** In the middle. */
  children: ReactNode;
}

const around = (angle: number, x: number, y: number) => ({ left: `${50 + x * Math.cos(angle)}%`, top: `${50 + y * Math.sin(angle)}%` }) as CSSProperties;

/** The shared screen of the games of tricks: everyone around the table, each one's card before them. */
export function FeltTable({ seats, dealerId, turnId, cards, winnerId, joinAddress, onClick, children }: Props) {
  return (
    <main className={`felt-screen vg vg-screen${cards.length > 0 ? ' has-cards' : ''}`} onClick={onClick}>
      <div className="felt-cloth" />
      <section>{children}</section>
      {seats.map((seat, rank) => {
        const angle = Math.PI / 2 + (rank * 2 * Math.PI) / seats.length;
        const played = cards.find((one) => one.playerId === seat.id);
        return [
          <article key={seat.id} className="felt-seat" style={around(angle, 40.5, 38.5)} aria-current={seat.id === turnId || undefined}>
            <div>
              <span className="felt-name">
                <span>{seat.name}</span> {seat.id === dealerId && <DealerButton />}
              </span>
              {seat.score !== undefined && <strong>{seat.score}</strong>}
              <span className="felt-note">{seat.note || '\u00a0'}</span>
            </div>
          </article>,
          played && (
            <div key={played.card} className="felt-played" style={around(angle, 20, 19.5)}>
              <PlayingCard card={played.card} dim={winnerId !== null && winnerId !== seat.id} />
            </div>
          ),
        ];
      })}
      <p className="felt-address vg-quiet">{joinAddress.replace(/^http:\/\/|\/$/g, '')}</p>
    </main>
  );
}
