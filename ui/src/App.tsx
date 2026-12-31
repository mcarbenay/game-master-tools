import { AmbianceScreen } from './ambiance/AmbianceScreen';
import { useRemote } from './ambiance/useRemote';
import { HomeScreen } from './table/HomeScreen';
import { useUpdates } from './updates/useUpdates';

export function App() {
  const remote = useRemote();
  const updates = useUpdates();
  const { state, table } = remote;

  if (!state || !table) return <p className="waiting">Connexion à la table…</p>;
  if (!table.active) return <HomeScreen table={table} remote={remote} updates={updates} />;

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
    />
  );
}
