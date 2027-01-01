import { useState } from 'react';
import { leave } from './api';
import type { Person, RoomState } from './types';
import { t } from '../i18n';

interface Props {
  me: Person;
  room: RoomState;
  onLeft: () => void;
}

/** The phone of a player. The character sheet is drawn as planned, but nothing in it works yet. */
export function PlayerScreen({ me, room, onLeft }: Props) {
  const [tab, setTab] = useState<'rolls' | 'table'>('table');
  const { playing, scene, screen, present } = room;

  return (
    <div className="player vg">
      <header className="vg-hero">
        <div>
          <h1 className="vg-name">{me.name}</h1>
          <p className="vg-quiet">{playing || t`Joueur`}</p>
        </div>
        <div className="malus soon">
          <span className="vg-quiet">{t`Malus`}</span>
          <strong>0</strong>
        </div>
      </header>
      <main>
        <p className="vg-quiet">{t`Ta fiche de personnage arrive bientôt. Ce qui est grisé ne fonctionne pas encore.`}</p>
        <fieldset disabled>
          <div className="vg-ask">
            <span>
              {t`Le MJ demande`}
              <br />
              <strong>{t`Aucun jet`}</strong>
            </span>
            <button type="button" className="vg-button">
              {t`Lancer`}
            </button>
          </div>
          <div className="half">
            <div className="vg-gauge">
              <div className="vg-gauge-head">
                <span>{t`Points`}</span>
              </div>
              <div className="vg-gauge-row">
                <button type="button" className="vg-step" aria-label={t`Points, moins`}>
                  −
                </button>
                <strong>0</strong>
                <button type="button" className="vg-step" aria-label={t`Points, plus`}>
                  +
                </button>
              </div>
            </div>
            <div className="vg-gauge">
              <div className="vg-gauge-head">
                <span>{t`Blessures`}</span>
              </div>
              <button type="button" className="vg-degree">
                {t`Ajouter`}
              </button>
            </div>
          </div>
          <div className="vg-gauge">
            <div className="vg-gauge-head">
              <span>{t`Fatigue`}</span>
            </div>
            <div className="vg-gauge-row">
              {[1, 2, 3, 4, 5].map((level) => (
                <button key={level} type="button" className="vg-degree" aria-label={t`Fatigue, niveau ${level}`}>
                  {level}
                </button>
              ))}
            </div>
          </div>
        </fieldset>
        <div className="vg-segments" role="group" aria-label={t`Rubriques de la fiche`}>
          <button type="button" className="vg-button" aria-pressed={tab === 'rolls'} onClick={() => setTab('rolls')}>
            {t`Jets`}
          </button>
          <button type="button" className="vg-button" aria-pressed={tab === 'table'} onClick={() => setTab('table')}>
            {t`Table`}
          </button>
        </div>
        {tab === 'rolls' ? (
          <fieldset disabled>
            {[t`Premier jet`, t`Deuxième jet`, t`Troisième jet`].map((roll) => (
              <button key={roll} type="button" className="vg-roll">
                <span>{roll}</span>
                <strong>+0</strong>
              </button>
            ))}
          </fieldset>
        ) : (
          <>
            {playing === null && <p>{t`La partie va bientôt commencer.`}</p>}
            {playing !== null && screen !== 'black' && scene && <h2>{scene.title}</h2>}
            <p>{t`À table : ${present.join(', ')}`}</p>
          </>
        )}
        <button type="button" className="vg-link" onClick={() => void leave().then(onLeft, () => {})}>
          {t`Ce n'est pas moi`}
        </button>
      </main>
    </div>
  );
}
