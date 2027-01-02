import type { SetupProps } from '../games/catalog';
import { GameSetup } from '../games/GameSetup';
import { t } from '../i18n';

export const YamsSetup = (props: SetupProps) => (
  <GameSetup
    {...props}
    title={t`Yams`}
    min={1}
    max={8}
    note={t`Le premier joueur est tiré au sort.`}
    onStart={(players) => void props.remote.send('StartYams', players)}
  />
);
