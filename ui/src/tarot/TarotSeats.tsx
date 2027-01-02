import { DealerButton } from '../games/DealerButton';
import { noteOf, type TarotState } from './types';
import { t } from '../i18n';

interface Props {
  tarot: TarotState;
  turnId: string | null;
  /** Whether the result of this deal may be known. */
  over: boolean;
}

/** Everyone's score, for the phones. */
export const TarotSeats = ({ tarot, turnId, over }: Props) => (
  <ul className="game-seats">
    {tarot.seats.map((seat, rank) => {
      const gained = tarot.result?.gained[rank] ?? 0;
      const note = [noteOf(tarot, seat), seat.tricks > 0 && t`plis : ${seat.tricks}`].filter(Boolean).join(', ');
      return (
        <li key={seat.id} aria-current={seat.id === turnId || undefined}>
          <span>
            {seat.name} {seat.id === tarot.dealerId && <DealerButton />}
          </span>
          <span className="vg-quiet">{over && tarot.result ? (gained > 0 ? `+${gained}` : gained) : note}</span>
          <strong>{seat.score - (over ? 0 : gained)}</strong>
        </li>
      );
    })}
  </ul>
);
