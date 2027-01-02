import type { PokerSeat } from './types';
import { t } from '../i18n';

/** What a seat is doing, in a word. */
export function statusOf({ stack, folded, allIn, playing }: PokerSeat) {
  if (folded) return t`Couché`;
  if (allIn) return t`Tapis`;
  return !playing && stack === 0 ? t`Éliminé` : '';
}

interface Props {
  seats: PokerSeat[];
  dealerId: string;
  turnId: string | null;
}

/** Everyone's chips, for the phones. */
export function PokerSeats({ seats, dealerId, turnId }: Props) {
  return (
    <ul className="poker-seats">
      {seats.map((seat) => (
        <li key={seat.id} className={seat.playing ? undefined : 'is-out'} aria-current={seat.id === turnId || undefined}>
          <span>
            {seat.name} {seat.id === dealerId && <DealerButton />}
          </span>
          <span className="vg-quiet">{[statusOf(seat), seat.bet > 0 && t`mise ${seat.bet}`].filter(Boolean).join(', ')}</span>
          <strong>{seat.stack}</strong>
        </li>
      ))}
    </ul>
  );
}

export const DealerButton = () => (
  <abbr className="poker-dealer" title={t`Donneur`}>
    D
  </abbr>
);
