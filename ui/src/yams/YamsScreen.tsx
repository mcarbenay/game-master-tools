import { useState } from 'react';
import { leave } from '../people/api';
import type { Person } from '../people/types';
import type { AskRoom } from '../people/useRoom';
import { lineOf, verdictOf, type YamsState } from './types';
import { YamsSheet } from './YamsSheet';
import { YamsTurn } from './YamsTurn';
import { t } from '../i18n';

interface Props {
  me: Person;
  yams: YamsState;
  ask: AskRoom;
  problem: string;
  /** For a player: this device changes hands. */
  onLeft?: () => void;
  /** Both for the game master alone. */
  onSettings?: () => void;
  onQuit?: () => void;
}

/** The phone of a player, or the tablet of the game master, who may play too. */
export function YamsScreen({ me, yams, ask, problem, onLeft, onSettings, onQuit }: Props) {
  const { players, turnId, step, last, winnerIds } = yams;
  /** Those without a phone, for whom the game master plays. */
  const [helped, setHelped] = useState<string[]>([]);
  const [leaving, setLeaving] = useState(false);
  const finished = winnerIds.length > 0;
  const current = players.find((player) => player.id === turnId)!;
  const mine = turnId === me.id;
  const helping = me.gameMaster && helped.includes(turnId);
  const invited = me.gameMaster || players.some((player) => player.id === me.id);
  const scorer = last && players.find((player) => player.id === last.playerId);

  return (
    <div className="yams vg">
      {onSettings ? (
        <header className="vg-tablebar">
          <img className="vg-emblem" src="/emblem.svg" alt="" />
          <span className="vg-name">{t`Yams`}</span>
          <div className="vg-group">
            <button type="button" className="vg-button" onClick={onSettings}>
              {t`Réglages`}
            </button>
            <button type="button" className="vg-button" aria-expanded={leaving} onClick={() => setLeaving(!leaving)}>
              {t`Quitter`}
            </button>
          </div>
        </header>
      ) : (
        <header className="vg-hero">
          <div>
            <p className="vg-name">{me.name}</p>
            <p className="vg-quiet">{t`Yams`}</p>
          </div>
        </header>
      )}
      <main>
        <section className="yams-play">
          {leaving && (
            <div className="vg-notice" role="alert">
              <p>{finished ? t`Revenir à l'accueil ?` : t`Quitter efface la partie en cours.`}</p>
              <button type="button" className="vg-button is-danger" onClick={onQuit}>
                {t`Quitter le Yams`}
              </button>
              <button type="button" className="vg-button" onClick={() => setLeaving(false)}>
                {t`Continuer à jouer`}
              </button>
            </div>
          )}
          {problem && <p className="notice">{problem}</p>}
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
        </section>
        <YamsSheet yams={yams} me={me.id} />
        {onLeft && (
          <button type="button" className="vg-link" onClick={() => void leave().then(onLeft, () => {})}>
            {t`Ce n'est pas moi`}
          </button>
        )}
      </main>
    </div>
  );
}
