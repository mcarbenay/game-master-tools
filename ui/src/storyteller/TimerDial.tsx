import { t } from '../i18n';
/** The place of the timer, which does not run yet. */
export function TimerDial() {
  return (
    <div className="vg-dial soon" role="img" aria-label={t`Minuteur, à venir`}>
      <strong>0:00</strong>
    </div>
  );
}
