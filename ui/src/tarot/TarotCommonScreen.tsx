import { cardName, PlayingCard } from '../games/PlayingCard';
import { FeltTable } from '../tricks/FeltTable';
import { useTrick } from '../tricks/useTrick';
import { bidNames, championsOf, dealOf, nameIn, noteOf, resultLines, sorted, type TarotState } from './types';
import { t } from '../i18n';

interface Props {
  tarot: TarotState;
  joinAddress: string;
  onClick: () => void;
}

export function TarotCommonScreen({ tarot, ...felt }: Props) {
  const { seats, dealerId, turnId, takerId, bid, called, dog, phase, slam, finished, result, lastTrick, asideTrumps } = tarot;
  const { ready, cards, winnerId } = useTrick(tarot);
  const over = ready && phase === 'over';
  const handfuls = lastTrick.length === 0 ? seats.filter((seat) => seat.handful.length > 0) : [];
  /** The cards to look at in the middle. */
  const shown = !over && phase === 'over' ? [] : dog;

  return (
    <FeltTable
      {...felt}
      seats={seats.map((seat, rank) => {
        const gained = result?.gained[rank] ?? 0;
        const note = [noteOf(tarot, seat), seat.tricks > 0 && t`plis : ${seat.tricks}`].filter(Boolean).join(', ');
        return {
          id: seat.id,
          name: seat.name,
          score: seat.score - (over ? 0 : gained),
          note: over && result ? (gained > 0 ? `+${gained}` : `${gained}`) : note,
        };
      })}
      dealerId={dealerId}
      turnId={ready ? turnId : null}
      cards={over ? [] : cards}
      winnerId={winnerId}
    >
      {over && finished && <h1 className="vg-name">{championsOf(tarot)}</h1>}
      {shown.length > 0 && (
        <>
          <p className="vg-quiet">{t`Le chien`}</p>
          <div className="felt-row">
            {sorted(shown).map((card) => (
              <PlayingCard key={card} card={card} />
            ))}
          </div>
        </>
      )}
      {over ? (
        <div className="felt-told" role="status">
          {resultLines(tarot).map((line) => (
            <strong key={line}>{line}</strong>
          ))}
        </div>
      ) : (
        takerId &&
        phase !== 'bidding' && (
          <div className="felt-told">
            <strong>{bidNames[bid]}</strong>
            <span>{nameIn(tarot, takerId)}</span>
            {called && <span>{t`appel : ${cardName(called)}`}</span>}
            {slam && <strong>{t`Chelem annoncé !`}</strong>}
          </div>
        )
      )}
      {asideTrumps.length > 0 && lastTrick.length === 0 && phase === 'playing' && <p>{t`Atouts écartés : ${asideTrumps.map(cardName).join(', ')}`}</p>}
      {handfuls.map((seat) => (
        <div key={seat.id} className="game-handful">
          <p>{t`Poignée de ${seat.name}`}</p>
          <div>
            {sorted(seat.handful).map((card) => (
              <PlayingCard key={card} card={card} />
            ))}
          </div>
        </div>
      ))}
      {handfuls.length === 0 && <p className="vg-quiet">{dealOf(tarot)}</p>}
    </FeltTable>
  );
}
