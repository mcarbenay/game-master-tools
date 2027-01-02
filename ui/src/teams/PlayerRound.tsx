import type { CSSProperties } from 'react';
import type { Person } from '../people/types';
import type { PlayerRef } from './types';

const COLOURS = ['#e0ad47', '#79c3e6', '#f2998a', '#8fd6a3', '#c6a5ee', '#e6c9a0', '#8fb0f0', '#e79ac4'];

/** A player is a round of their own colour, where a character is a square portrait. */
export function PlayerRound({ player, people, large = false }: { player: PlayerRef; people: Person[]; large?: boolean }) {
  // The same colour on every page. Someone who has left the table keeps one too.
  const known = people.findIndex((person) => person.id === player.id);
  const index = known >= 0 ? known : [...player.id].reduce((sum, letter) => sum + letter.charCodeAt(0), 0);
  return (
    <i
      className={large ? 'player-round is-large' : 'player-round'}
      style={{ '--tone': COLOURS[index % COLOURS.length] } as CSSProperties}
      title={player.name}
      aria-hidden="true"
    >
      {player.name.charAt(0).toUpperCase()}
    </i>
  );
}
