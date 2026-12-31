import { useState } from 'react';
import { leave } from './api';
import type { Person, RoomState } from './types';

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
          <p className="vg-quiet">{playing || 'Joueur'}</p>
        </div>
        <div className="malus soon">
          <span className="vg-quiet">Malus</span>
          <strong>0</strong>
        </div>
      </header>
      <main>
        <p className="vg-quiet">Ta fiche de personnage arrive bientôt. Ce qui est grisé ne fonctionne pas encore.</p>
        <fieldset disabled>
          <div className="vg-ask">
            <span>
              Le MJ demande
              <br />
              <strong>Aucun jet</strong>
            </span>
            <button type="button" className="vg-button">
              Lancer
            </button>
          </div>
          <div className="half">
            <div className="vg-gauge">
              <div className="vg-gauge-head">
                <span>Points</span>
              </div>
              <div className="vg-gauge-row">
                <button type="button" className="vg-step" aria-label="Points, moins">
                  −
                </button>
                <strong>0</strong>
                <button type="button" className="vg-step" aria-label="Points, plus">
                  +
                </button>
              </div>
            </div>
            <div className="vg-gauge">
              <div className="vg-gauge-head">
                <span>Blessures</span>
              </div>
              <button type="button" className="vg-degree">
                Ajouter
              </button>
            </div>
          </div>
          <div className="vg-gauge">
            <div className="vg-gauge-head">
              <span>Fatigue</span>
            </div>
            <div className="vg-gauge-row">
              {[1, 2, 3, 4, 5].map((level) => (
                <button key={level} type="button" className="vg-degree" aria-label={`Fatigue, niveau ${level}`}>
                  {level}
                </button>
              ))}
            </div>
          </div>
        </fieldset>
        <div className="vg-segments" role="group" aria-label="Rubriques de la fiche">
          <button type="button" className="vg-button" aria-pressed={tab === 'rolls'} onClick={() => setTab('rolls')}>
            Jets
          </button>
          <button type="button" className="vg-button" aria-pressed={tab === 'table'} onClick={() => setTab('table')}>
            Table
          </button>
        </div>
        {tab === 'rolls' ? (
          <fieldset disabled>
            {['Premier jet', 'Deuxième jet', 'Troisième jet'].map((roll) => (
              <button key={roll} type="button" className="vg-roll">
                <span>{roll}</span>
                <strong>+0</strong>
              </button>
            ))}
          </fieldset>
        ) : (
          <>
            {playing === null && <p>La partie va bientôt commencer.</p>}
            {playing !== null && screen !== 'black' && scene && <h2>{scene.title}</h2>}
            <p>À table : {present.join(', ')}</p>
          </>
        )}
        <button type="button" className="vg-link" onClick={() => void leave().then(onLeft, () => {})}>
          Ce n'est pas moi
        </button>
      </main>
    </div>
  );
}
