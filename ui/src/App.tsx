import { useEffect, useState } from 'react';
import { useRemote } from './ambiance/useRemote';
import { acceptInvitation } from './people/api';
import { CommonScreen } from './people/CommonScreen';
import { PlayerScreen } from './people/PlayerScreen';
import type { Person, RoomState } from './people/types';
import { useRoom, type AskRoom } from './people/useRoom';
import { WelcomeScreen } from './people/WelcomeScreen';
import { HomeScreen } from './table/HomeScreen';
import { MasterBar, type Place } from './table/MasterBar';
import { TeamsScreen } from './teams/TeamsScreen';
import { SettingsScreen } from './settings/SettingsScreen';
import { StorytellerScreen } from './storyteller/StorytellerScreen';
import { ExtraScreen } from './extras/ExtraScreen';
import type { ExtraView } from './extras/types';
import { LockScreen } from './locks/LockScreen';
import { useUpdates } from './updates/useUpdates';
import { BeloteScreen } from './belote/BeloteScreen';
import { TarotScreen } from './tarot/TarotScreen';
import type { OwnHand } from './tricks/types';
import { HorseScreen } from './horses/HorseScreen';
import { PokerScreen } from './poker/PokerScreen';
import type { OwnCards } from './poker/types';
import { YamsScreen } from './yams/YamsScreen';
import { t } from './i18n';

const isCommonScreen = location.pathname.startsWith('/screen');

export function App() {
  const { room, me, sheet, cards, hand, view, marks, ask, problem: refusal, reconnect } = useRoom();
  const [invitation] = useState(() => new URLSearchParams(location.search).get('invite'));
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

  if (!room || accepting) return <p className="waiting">{t`Connexion à la table…`}</p>;
  if (isCommonScreen) return <CommonScreen room={room} view={view} marks={marks} />;
  if (room.locked) return <LockScreen />;
  if (me === undefined) return <p className="waiting">{t`Connexion à la table…`}</p>;
  if (me?.gameMaster) return <GameMasterApp me={me} room={room} cards={cards} hand={hand} view={view} ask={ask} problem={refusal} />;
  if (me && room.extra) return <ExtraScreen me={me} extra={room.extra} view={view} ask={ask} problem={refusal} onLeft={reconnect} />;
  if (me && room.poker) return <PokerScreen me={me} poker={room.poker} cards={cards} ask={ask} problem={refusal} onLeft={reconnect} />;
  if (me && room.belote) return <BeloteScreen me={me} belote={room.belote} hand={hand} ask={ask} problem={refusal} onLeft={reconnect} />;
  if (me && room.tarot) return <TarotScreen me={me} tarot={room.tarot} hand={hand} ask={ask} problem={refusal} onLeft={reconnect} />;
  if (me && room.horses) return <HorseScreen me={me} horses={room.horses} ask={ask} problem={refusal} onLeft={reconnect} />;
  if (me && room.yams) return <YamsScreen me={me} yams={room.yams} ask={ask} problem={refusal} onLeft={reconnect} />;
  if (me && !room.needsGameMaster) return <PlayerScreen me={me} room={room} sheet={sheet} ask={ask} problem={refusal} onLeft={reconnect} />;
  return <WelcomeScreen key={problem} room={room} problem={problem} onArrived={reconnect} />;
}

interface GameMasterProps {
  me: Person;
  room: RoomState;
  cards: OwnCards | null;
  hand: OwnHand | null;
  view: ExtraView | null;
  ask: AskRoom;
  problem: string;
}

function GameMasterApp({ me, room, cards, hand, view, ask, problem }: GameMasterProps) {
  const remote = useRemote();
  const updates = useUpdates();
  const { state, table } = remote;

  const [place, setPlace] = useState<Place>('play');
  const [chosen, setChosen] = useState<string | null>(null);
  const active = table?.active ?? null;

  // Leaving a game, from any screen, brings everyone home.
  const playing = active !== null;
  useEffect(() => setPlace('play'), [playing]);
  // Each page starts at its top, whatever the scrolling of the one before.
  useEffect(() => {
    window.scrollTo(0, 0);
  }, [place, playing]);

  if (!state || !table) return <p className="waiting">{t`Connexion à la table…`}</p>;

  const openSettings = () => setPlace('settings');
  const updateReady = Boolean(updates.status?.available);
  if (!active || place !== 'play') {
    const openCampaign = (id: string) => {
      setChosen(id);
      setPlace('play');
    };
    return (
      <div className="master vg">
        <MasterBar place={place} onPlace={setPlace} playing={playing} updateReady={updateReady} remote={remote} />
        {place === 'play' && <HomeScreen table={table} room={room} remote={remote} chosen={chosen} onChoose={setChosen} />}
        {place === 'teams' && <TeamsScreen table={table} room={room} remote={remote} onCampaign={playing ? null : openCampaign} />}
        {place === 'settings' && <SettingsScreen remote={remote} state={state} table={table} updates={updates} room={room} />}
      </div>
    );
  }

  if (active.boardGame) {
    const frame = { me, ask, problem, onSettings: openSettings, onQuit: () => void remote.send('CloseGame') };
    if (room.extra) return <ExtraScreen {...frame} extra={room.extra} view={view} />;
    if (room.poker) return <PokerScreen {...frame} poker={room.poker} cards={cards} />;
    if (room.belote) return <BeloteScreen {...frame} belote={room.belote} hand={hand} />;
    if (room.tarot) return <TarotScreen {...frame} tarot={room.tarot} hand={hand} />;
    if (room.horses) return <HorseScreen {...frame} horses={room.horses} />;
    if (room.yams) return <YamsScreen {...frame} yams={room.yams} />;
    return <p className="waiting">{t`Connexion à la table…`}</p>;
  }

  const { campaignId, sessionId } = active;
  const campaign = table.campaigns.find((c) => c.id === campaignId) ?? null;
  // Another game starts with fresh screens.
  return (
    <StorytellerScreen
      key={`${campaignId} ${sessionId}`}
      remote={remote}
      state={state}
      campaign={campaign}
      updateReady={updateReady}
      onSettings={openSettings}
      room={room}
    />
  );
}
