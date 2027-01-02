import { ladder, pointOf, ring, stable } from './board';
import { HOME, type HorseMove, type HorseSeat } from './types';
import { t } from '../i18n';

/** Head of a horse, in a square of 24. */
const HEAD = 'M6.5 21.5h12c.6-7-.4-11.8-3.4-14.8L15.5 3l-3.600 2.200C8 6 5.600 8.600 4.300 12.200l-1 2.600c-.3 1 .1 1.900 1 2.300l1.500.6c.8.2 1.500-.1 2-.7l1-1.200c1.200.2 2.300 0 3.300-.6-.5 2.600-4.800 3.200-5.600 6.300z';

interface Props {
  seats: HorseSeat[];
  /** What may be chosen here, for the player of this turn. */
  moves?: HorseMove[];
  turnId: string | null;
  onMove?: (horse: number) => void;
}

/** The board, its stables in the corners and its horses. */
export function HorseBoard({ seats, moves = [], turnId, onMove }: Props) {
  const mover = seats.find((seat) => seat.id === turnId);
  return (
    <svg className="horse-board" viewBox="-0.6 -0.6 15.2 15.2" role="img" aria-label={t`Plateau des petits chevaux`}>
      {[0, 1, 2, 3].map((corner) => {
        const seat = seats.find((one) => one.corner === corner);
        const [x, y] = stable(corner);
        return (
          <g key={corner} className={`horse-${corner}${seat ? '' : ' is-empty'}`} data-turn={seat !== undefined && seat.id === turnId}>
            <rect className="horse-stable" x={x - 2.75} y={y - 2.75} width="5.5" height="5.5" rx="0.7" />
            {seat && (
              <text x={x} y={y + 2.3} textAnchor="middle">
                {seat.name.length > 11 ? `${seat.name.slice(0, 10)}…` : seat.name}
              </text>
            )}
            {ladder(corner).map(([cx, cy], step) => (
              <g key={step}>
                <rect className="horse-step" x={cx - 0.43} y={cy - 0.43} width="0.86" height="0.86" rx="0.14" />
                <text className="horse-number" x={cx} y={cy + 0.19} textAnchor="middle">
                  {step + 1}
                </text>
              </g>
            ))}
          </g>
        );
      })}
      {ring.map(([x, y], square) => (
        <circle key={square} className={square % 14 === 0 ? `horse-square is-start horse-${square / 14}` : 'horse-square'} cx={x} cy={y} r="0.42" />
      ))}
      <path className="horse-home" d="M7 6.3 7.7 7 7 7.7 6.3 7z" />
      {mover &&
        moves.map(({ horse, to }) => {
          const [x, y] = pointOf(to, mover.corner, horse);
          return <circle key={horse} className="horse-target" cx={x} cy={y} r="0.52" />;
        })}
      {seats.flatMap((seat) =>
        seat.horses.map((place, horse) => {
          const [x, y] = pointOf(place, seat.corner, horse);
          const open = seat.id === turnId && moves.some((move) => move.horse === horse);
          return (
            <g
              key={`${seat.id} ${horse}`}
              className={`horse horse-${seat.corner}${open ? ' is-open' : ''}`}
              style={{ transform: `translate(${x}px, ${y}px)` }}
              onClick={open && onMove ? () => onMove(horse) : undefined}
            >
              {place === HOME && <circle className="horse-arrived" r="0.78" />}
              {open && <circle className="horse-reach" r="0.95" />}
              <path d={HEAD} transform="translate(-0.72 -0.82) scale(0.06)" />
            </g>
          );
        }),
      )}
    </svg>
  );
}
