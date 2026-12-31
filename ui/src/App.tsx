import { useEffect, useState } from 'react';
import { AmbianceScreen } from './ambiance/AmbianceScreen';
import { useRemote } from './ambiance/useRemote';
import { acceptInvitation } from './people/api';
import { CommonScreen } from './people/CommonScreen';
import { PlayerScreen } from './people/PlayerScreen';
import type { RoomState } from './people/types';
import { useRoom } from './people/useRoom';
import { WelcomeScreen } from './people/WelcomeScreen';
import { HomeScreen } from './table/HomeScreen';
import { useUpdates } from './updates/useUpdates';

const isCommonScreen = location.pathname.startsWith('/ecran');

export function App() {
  const { room, me, reconnect } = useRoom();
  const [invitation] = useState(() => new URLSearchParams(location.search).get('mj'));
  const [accepting, setAccepting] = useState(invitation !== null);
  const [problem, setProblem] = useState('');

  useEffect(() => {
    if (!invitation) return;
    // Out of the address first, so that a reload does not use it twice.
    history.replaceState(null, '', '/');
    acceptInvitation(invitation)
      .then(reconnect, (error: Error) => setProblem(error.message))
      .finally(() => setAccepting(false));
  }, [invitation, reconnect]);

  if (!room || accepting) return <p className="waiting">Connexion à la table…</p>;
  if (isCommonScreen) return <CommonScreen room={room} />;
  if (me === undefined) return <p className="waiting">Connexion à la table…</p>;
  if (me?.gameMaster) return <GameMasterApp room={room} />;
  if (me && !room.needsGameMaster) return <PlayerScreen me={me} room={room} onLeft={reconnect} />;
  return <WelcomeScreen key={problem} room={room} problem={problem} onArrived={reconnect} />;
}

function GameMasterApp({ room }: { room: RoomState }) {
  const remote = useRemote();
  const updates = useUpdates();
  const { state, table } = remote;

  if (!state || !table) return <p className="waiting">Connexion à la table…</p>;
  if (!table.active) return <HomeScreen table={table} remote={remote} updates={updates} room={room} />;

  const { campaignId, sessionId } = table.active;
  const campaign = table.campaigns.find((c) => c.id === campaignId) ?? null;
  // Another game starts with fresh screens.
  return (
    <AmbianceScreen
      key={`${campaignId} ${sessionId}`}
      remote={remote}
      state={state}
      campaign={campaign}
      updates={updates}
      room={room}
    />
  );
}
