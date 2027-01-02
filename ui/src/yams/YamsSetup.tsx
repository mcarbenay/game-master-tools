import type { Remote } from '../ambiance/useRemote';
import { GameSetup } from '../games/GameSetup';
import type { RoomState } from '../people/types';
import { t } from '../i18n';

interface Props {
  room: RoomState;
  remote: Remote;
  onClose: () => void;
}

export const YamsSetup = (props: Props) => (
  <GameSetup
    {...props}
    title={t`Yams`}
    min={1}
    max={8}
    note={t`Le premier joueur est tiré au sort.`}
    onStart={(players) => void props.remote.send('StartYams', players)}
  />
);
