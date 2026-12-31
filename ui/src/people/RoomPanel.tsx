import { useState } from 'react';
import type { Remote } from '../ambiance/useRemote';
import { QrCode } from './QrCode';
import type { Person, RoomState, ScreenMode } from './types';

const modes: { id: ScreenMode; label: string }[] = [
  { id: 'scene', label: 'Scène' },
  { id: 'join', label: 'QR code' },
  { id: 'black', label: 'Noir' },
];

/** What the game master does with the common screen and the people around the table. */
export function RoomPanel({ room, remote }: { room: RoomState; remote: Remote }) {
  const { people, send, ask } = remote;
  const [invitation, setInvitation] = useState<string | null>(null);
  const players = people.filter((p) => !p.gameMaster);

  return (
    <div className="room-panel">
      {room.playing !== null && (
        <div className="vg-segments" role="group" aria-label="Écran partagé">
          {modes.map((mode) => (
            <button
              key={mode.id}
              type="button"
              className="vg-button"
              aria-pressed={room.screen === mode.id}
              onClick={() => void send('SetScreen', mode.id)}
            >
              {mode.label}
            </button>
          ))}
        </div>
      )}
      <p className="vg-quiet">Écran partagé, à ouvrir sur la télé : {room.joinAddress}ecran</p>

      <ul className="people" aria-label="Joueurs">
        {players.map((player) => (
          <PlayerRow key={player.id} player={player} present={room.present.includes(player.name)} send={send} />
        ))}
        {players.length === 0 && (
          <li className="vg-quiet">Aucun joueur pour l'instant. Ils arrivent avec le QR code de l'écran partagé.</li>
        )}
      </ul>

      {invitation ? (
        <div className="invitation">
          <QrCode text={invitation} label="QR code pour ajouter une tablette au MJ" />
          <div>
            <p>Scanne ce code avec l'autre tablette du MJ. Il sert une seule fois, pendant 5 minutes.</p>
            <button type="button" className="vg-button" onClick={() => setInvitation(null)}>
              Masquer le code
            </button>
          </div>
        </div>
      ) : (
        <div>
          <button
            type="button"
            className="vg-button"
            onClick={() => void ask<string>('InviteDevice').then(setInvitation)}
          >
            Ajouter une tablette au MJ
          </button>
        </div>
      )}
    </div>
  );
}

function PlayerRow({ player, present, send }: { player: Person; present: boolean; send: Remote['send'] }) {
  const [asking, setAsking] = useState<'role' | 'removal' | null>(null);

  if (asking) {
    return (
      <li>
        <span>
          {asking === 'role' ? `${player.name} devient le MJ, et tu deviens joueur ?` : `Retirer ${player.name} ?`}
        </span>
        <button
          type="button"
          className="vg-button"
          onClick={() =>
            void send(asking === 'role' ? 'HandOver' : 'RemovePerson', player.id).then(() => setAsking(null))
          }
        >
          {asking === 'role' ? 'Passer la main' : 'Retirer'}
        </button>
        <button type="button" className="vg-link" onClick={() => setAsking(null)}>
          Annuler
        </button>
      </li>
    );
  }

  return (
    <li>
      <span>
        {player.name} <span className={present ? 'vg-ready' : 'vg-quiet'}>{present ? 'à table' : 'absent'}</span>
      </span>
      <button
        type="button"
        className="vg-link"
        aria-label={`Passer la main à ${player.name}`}
        onClick={() => setAsking('role')}
      >
        Passer la main
      </button>
      <button
        type="button"
        className="vg-link"
        aria-label={`Retirer ${player.name}`}
        onClick={() => setAsking('removal')}
      >
        Retirer
      </button>
    </li>
  );
}
