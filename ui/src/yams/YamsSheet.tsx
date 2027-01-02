import type { CSSProperties } from 'react';
import { lowerLines, upperLines, type YamsState } from './types';
import { t } from '../i18n';

interface Props {
  yams: YamsState;
  /** Who reads it: their scores come first, since a phone does not show eight columns. */
  me?: string;
}

/** The scores of everyone, as on paper. */
export function YamsSheet({ yams, me }: Props) {
  const { turnId, last, winnerIds } = yams;
  const players = [...yams.players].sort((a, b) => Number(b.id === me) - Number(a.id === me));
  const marked = winnerIds.length > 0 ? winnerIds : [turnId];
  const mark = (id: string) => (marked.includes(id) ? 'is-current' : undefined);

  const lines = (all: typeof upperLines) =>
    all.map(({ box, name }) => (
      <tr key={box}>
        <th scope="row">{name}</th>
        {players.map(({ id, scores }) => (
          <td key={id} className={mark(id)} data-last={last?.playerId === id && last.box === box}>
            {scores[box]}
          </td>
        ))}
      </tr>
    ));

  return (
    <div className="yams-sheet" style={{ '--players': players.length } as CSSProperties}>
      <table>
        <thead>
          <tr>
            <td />
            {players.map(({ id, name }) => (
              <th key={id} scope="col" className={mark(id)}>
                <span>{name}</span>
              </th>
            ))}
          </tr>
        </thead>
        <tbody>
          {lines(upperLines)}
          <tr className="is-sum">
            <th scope="row">{t`Bonus dès 63`}</th>
            {players.map(({ id, upper, bonus }) => (
              <td key={id} className={mark(id)}>
                {bonus > 0 ? `+${bonus}` : `${upper}/63`}
              </td>
            ))}
          </tr>
        </tbody>
        <tbody>{lines(lowerLines)}</tbody>
        <tfoot>
          <tr className="is-sum">
            <th scope="row">{t`Total`}</th>
            {players.map(({ id, total }) => (
              <td key={id} className={mark(id)}>
                <strong>{total}</strong>
              </td>
            ))}
          </tr>
        </tfoot>
      </table>
    </div>
  );
}
