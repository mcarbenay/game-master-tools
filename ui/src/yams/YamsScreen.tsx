import { useState } from 'react';
import { GameFrame, type GameFrameProps } from '../games/GameFrame';
import type { AskRoom } from '../people/useRoom';
import { lineOf, verdictOf, type YamsState } from './types';
import { YamsSheet } from './YamsSheet';
import { YamsTurn } from './YamsTurn';
import { t } from '../i18n';

interface Props extends GameFrameProps {
  yams: YamsState;
  ask: AskRoom;
}

export function YamsScreen({ yams, ask, ...frame }: Props) {
  const { me } = frame;
  const { players, turnId, step, last, winnerIds } = yams;
  /** Those without a phone, for whom the game master plays. */
  const [helped, setHelped] = useState<string[]>([]);
  const finished = winnerIds.length > 0;
  const current = players.find((player) => player.id === turnId)!;
  const mine = turnId === me.id;
  const helping = me.gameMaster && helped.includes(turnId);
  const invited = me.gameMaster || players.some((player) => player.id === me.id);
  const scorer = last && players.find((player) => player.id === last.playerId);

  return (
    <GameFrame {...frame} title={t`Yams`} finished={finished} aside={<YamsSheet yams={yams} me={me.id} />}>
      <h1>{finished ? verdictOf(yams) : mine ? t`À toi de jouer` : t`À ${current.name} de jouer`}</h1>
      {last && scorer && !finished && yams.throws === 0 && (
        <p className="vg-quiet">{t`${scorer.name} : ${lineOf(last.box).name}, ${last.points}`}</p>
      )}
      {!finished && <YamsTurn yams={yams} ask={ask} playing={mine || helping} />}
      {!finished && me.gameMaster && !mine && (
        <label className="vg-check">
          <input
            type="checkbox"
            checked={helping}
            onChange={() => setHelped(helping ? helped.filter((id) => id !== turnId) : [...helped, turnId])}
          />
          {t`Jouer pour ${current.name} sur cet appareil`}
        </label>
      )}
      {finished && invited && (
        <button type="button" className="vg-button is-primary" onClick={() => void ask('PlayYamsAgain', step)}>
          {t`Rejouer`}
        </button>
      )}
    </GameFrame>
  );
}
