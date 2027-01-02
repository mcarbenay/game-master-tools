import { useEffect, useState } from 'react';
import { createRoot } from 'react-dom/client';
import { viginti, type MatchState } from './viginti';
import './style.css';

interface Table {
  cards: number;
  round: number;
  scores: Record<string, number>;
  /** Those who have played in this round. */
  played: string[];
  last: { cards: Record<string, number>; winner: string | null } | null;
}

interface Mine {
  hand: number[];
  chosen: number | null;
}

type State = MatchState<Table, Mine>;

function Game() {
  const [state, setState] = useState<State | null>(null);
  useEffect(() => viginti.onState<Table, Mine>(setState), []);
  if (!state) return null;
  const say = (fr: string, en: string) => (state.language === 'en' ? en : fr);
  return state.me ? <Phone state={state} say={say} /> : <CommonScreen state={state} say={say} />;
}

interface Props {
  state: State;
  say: (fr: string, en: string) => string;
}

function Phone({ state, say }: Props) {
  const { table, mine, finished, me, players } = state;
  const plays = players.some(({ id }) => id === me!.id);
  return (
    <main className="vg phone">
      <h1>{title(state, say)}</h1>
      {mine && !finished && (
        <>
          <div className="hand" role="group" aria-label={say('Tes cartes', 'Your cards')}>
            {mine.hand.map((card) => (
              <button
                key={card}
                type="button"
                className="card"
                aria-pressed={card === mine.chosen}
                onClick={() => void viginti.play({ round: table.round, card })}
              >
                {card}
              </button>
            ))}
          </div>
          <p className="vg-quiet">
            {mine.chosen === null
              ? say('Choisis une carte. Personne ne la voit.', 'Choose a card. Nobody sees it.')
              : say("Tu peux encore changer, tant que tout le monde n'a pas joué.", 'You may still change, until everyone has played.')}
          </p>
        </>
      )}
      {finished && (plays || me!.gameMaster) && (
        <button type="button" className="vg-button is-primary" onClick={() => void viginti.play({ again: true })}>
          {say('Rejouer', 'Play again')}
        </button>
      )}
      <Scores state={state} say={say} />
    </main>
  );
}

const CommonScreen = (props: Props) => (
  <main className="vg vg-screen common">
    <h1 className="vg-name">{title(props.state, props.say)}</h1>
    <Scores {...props} />
  </main>
);

function Scores({ state: { players, table, finished }, say }: Props) {
  return (
    <ul className="scores">
      {players.map(({ id, name }) => (
        <li key={id} data-winner={table.last?.winner === id}>
          <span>{name}</span>
          <span className="vg-quiet">{!finished && table.played.includes(id) && say('a joué', 'has played')}</span>
          <span className="card is-small">{table.last?.cards[id] ?? ' '}</span>
          <strong>{table.scores[id]}</strong>
        </li>
      ))}
    </ul>
  );
}

function title({ table, players, finished }: State, say: Props['say']) {
  if (!finished) return say(`Manche ${table.round} sur ${table.cards}`, `Round ${table.round} of ${table.cards}`);
  const best = Math.max(...Object.values(table.scores));
  const winners = players.filter(({ id }) => table.scores[id] === best).map(({ name }) => name);
  return winners.length > 1
    ? say(`Égalité : ${winners.join(', ')}`, `A tie: ${winners.join(', ')}`)
    : say(`${winners[0]} gagne la partie`, `${winners[0]} wins the game`);
}

createRoot(document.getElementById('root')!).render(<Game />);
