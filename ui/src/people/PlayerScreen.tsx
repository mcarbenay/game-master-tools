import { leave } from './api';
import type { Person, RoomState } from './types';

/** Until the character sheets exist, a player only sees that they have arrived. */
export function PlayerScreen({ me, room, onLeft }: { me: Person; room: RoomState; onLeft: () => void }) {
  return (
    <main className="welcome vg">
      <img src="/embleme.svg" alt="Viginti" />
      <h1>Bienvenue, {me.name}</h1>
      <p>{room.playing === null ? 'La partie va bientôt commencer.' : room.playing || 'La partie est en cours.'}</p>
      <p className="vg-quiet">Ta fiche de personnage arrivera ici.</p>
      <button type="button" className="vg-link" onClick={() => void leave().then(onLeft, () => {})}>
        Ce n'est pas moi
      </button>
    </main>
  );
}
