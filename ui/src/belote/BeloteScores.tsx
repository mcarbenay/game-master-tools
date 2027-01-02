import { teamName, type BeloteState } from './types';
import { t } from '../i18n';

interface Props {
  belote: BeloteState;
  /** Whether the result of this deal may be known. */
  over: boolean;
}

/** What each team has. */
export const BeloteScores = ({ belote, over }: Props) => (
  <table className="game-scores">
    <thead>
      <tr>
        <th scope="col">{t`Partie en ${belote.target}`}</th>
        <th scope="col">{t`Plis`}</th>
        <th scope="col">{t`Score`}</th>
      </tr>
    </thead>
    <tbody>
      {[0, 1].map((team) => {
        const gained = belote.result?.gained[team] ?? 0;
        return (
          <tr key={team}>
            <th scope="row">{teamName(belote, team)}</th>
            <td>{belote.tricks[team]}</td>
            <td>
              {over && belote.result && <span className="vg-quiet">+{gained}</span>} <strong>{belote.scores[team] - (over ? 0 : gained)}</strong>
            </td>
          </tr>
        );
      })}
    </tbody>
  </table>
);
