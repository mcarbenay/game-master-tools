import { useState } from 'react';
import type { Remote } from '../ambiance/useRemote';
import { GameSetup } from '../games/GameSetup';
import type { RoomState } from '../people/types';
import type { ExtraGame } from './types';

interface Props {
  packageId: string;
  game: ExtraGame;
  room: RoomState;
  remote: Remote;
  onClose: () => void;
}

export function ExtraSetup({ packageId, game, ...props }: Props) {
  const { id, name, minPlayers, maxPlayers, note, options } = game;
  const [chosen, setChosen] = useState<Record<string, string>>({});
  const [starting, setStarting] = useState(false);

  const start = async (players: string[]) => {
    if (starting) return;
    setStarting(true); // Its server takes a few seconds to start.
    await props.remote.send('StartExtra', players, packageId, id, chosen);
    setStarting(false);
  };

  return (
    <GameSetup {...props} title={name} min={minPlayers} max={maxPlayers} note={note ?? ''} onStart={(players) => void start(players)}>
      {options.map((option) => (
        <label key={option.id} className="vg-field">
          {option.name}
          <select
            className="vg-input"
            value={chosen[option.id] ?? option.start}
            onChange={(event) => setChosen({ ...chosen, [option.id]: event.target.value })}
          >
            {option.choices.map((choice) => (
              <option key={choice.value} value={choice.value}>
                {choice.name}
              </option>
            ))}
          </select>
        </label>
      ))}
    </GameSetup>
  );
}
