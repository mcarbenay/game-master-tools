import { t } from '../i18n';

interface Props {
  name: string;
  busy: boolean;
  onSkip: () => void;
}

/** For the game master, when a phone does not answer. */
export const SkipLink = ({ name, busy, onSkip }: Props) => (
  <p>
    <button type="button" className="vg-link" disabled={busy} onClick={onSkip}>
      {t`${name} ne répond pas ? Jouer à sa place`}
    </button>
  </p>
);
