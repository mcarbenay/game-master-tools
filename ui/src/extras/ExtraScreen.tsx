import { GameFrame, type GameFrameProps } from '../games/GameFrame';
import type { AskRoom } from '../people/useRoom';
import { ExtraPage } from './ExtraPage';
import type { ExtraState, ExtraView } from './types';

interface Props extends GameFrameProps {
  extra: ExtraState;
  view: ExtraView | null;
  ask: AskRoom;
}

export function ExtraScreen({ extra, view, ask, ...frame }: Props) {
  // A command without an answer gives undefined, and null when it was refused.
  const play = async (move: unknown) => (await ask('PlayExtra', extra.id, move)) !== null;
  return (
    <GameFrame {...frame} title={extra.title} finished={extra.finished} aside={null}>
      <ExtraPage key={extra.id} extra={extra} view={view} me={frame.me} onPlay={play} />
    </GameFrame>
  );
}

export function ExtraCommonScreen({ extra, view, onClick }: { extra: ExtraState; view: ExtraView | null; onClick: () => void }) {
  return (
    <main className="extra-common vg vg-screen" onClick={onClick}>
      <ExtraPage key={extra.id} extra={extra} view={view} me={null} />
    </main>
  );
}
