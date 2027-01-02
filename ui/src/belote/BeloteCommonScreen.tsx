import { PlayingCard, SuitIcon, suitName } from '../games/PlayingCard';
import { FeltTable } from '../tricks/FeltTable';
import { useTrick } from '../tricks/useTrick';
import { BeloteScores } from './BeloteScores';
import { declarationLine, resultLines, royalIn, teamName, type BeloteState } from './types';
import { t } from '../i18n';

interface Props {
  belote: BeloteState;
  joinAddress: string;
  onClick: () => void;
}

export function BeloteCommonScreen({ belote, ...felt }: Props) {
  const { seats, dealerId, turnId, takerId, trump, turnUp, phase, round, tricks, winners, declarations } = belote;
  const { ready, cards, winnerId } = useTrick(belote);
  const over = ready && phase === 'over';
  const royal = royalIn(belote, cards);
  // Said once, during the second trick.
  const announced = ready && !over && tricks[0] + tricks[1] === 1 ? declarations : [];

  return (
    <FeltTable
      {...felt}
      seats={seats.map(({ id, name }) => ({ id, name, note: id === takerId ? t`a pris` : '' }))}
      dealerId={dealerId}
      turnId={ready ? turnId : null}
      cards={over ? [] : cards}
      winnerId={winnerId}
    >
      {over && winners !== null && <h1 className="vg-name">{t`${teamName(belote, winners)} gagnent la partie !`}</h1>}
      {phase === 'bidding' && turnUp && (
        <>
          <div className="felt-row">
            <PlayingCard card={turnUp} />
          </div>
          <p className="vg-quiet">{round === 1 ? t`Premier tour` : t`Deuxième tour`}</p>
        </>
      )}
      {over && (
        <div className="felt-told" role="status">
          {resultLines(belote).map((line) => (
            <strong key={line}>{line}</strong>
          ))}
        </div>
      )}
      {trump && !over && (
        <p className="felt-told">
          <strong>
            <SuitIcon suit={trump} /> {t`Atout ${suitName(trump)}`}
          </strong>
        </p>
      )}
      {royal && !over && <p className="game-said">{royal}</p>}
      {announced.map((one) => (
        <p key={one.playerId + one.card}>{declarationLine(belote, one)}</p>
      ))}
      <BeloteScores belote={belote} over={over} />
    </FeltTable>
  );
}
