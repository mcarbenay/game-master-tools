import { Link } from 'wouter';
import type { SessionProgress } from './teams';
import { formatDate } from './scenario';
import { locale, t } from './i18n';

const RADIUS = 860;
const TOP = 34;
/** In degrees: between two sessions, and between two notches. */
const STEP = 10;
const NOTCH = STEP / 10;
/** Further from the top, a session is out of sight. */
const REACH = 2;

const day = new Intl.DateTimeFormat(locale, { dateStyle: 'long' });

const at = (degrees: number, radius = RADIUS) => {
  const angle = (degrees * Math.PI) / 180;
  return { x: radius * Math.sin(angle), y: TOP + RADIUS - radius * Math.cos(angle) };
};

const notches = Array.from({ length: 61 }, (_, index) => index - 30).map((index) => {
  const from = at(index * NOTCH);
  const to = at(index * NOTCH, RADIUS + (index % 5 ? 7 : 13));
  return `M${from.x} ${from.y}L${to.x} ${to.y}`;
});

/** The dial of Viginti, turned to where a team stands: each mark is a session. */
export function Dial({ sessions, root }: { sessions: SessionProgress[]; root: string }) {
  const current = sessions.findIndex((one) => one.current);
  const top = current < 0 ? sessions.length - 1 : current;
  const detail = ({ session, done, total, playedAt, current: isCurrent }: SessionProgress) =>
    isCurrent && done > 0
      ? t`scènes jouées : ${done} sur ${total}`
      : playedAt
        ? day.format(new Date(playedAt))
        : session.date
          ? formatDate(session.date)
          : t`à venir`;

  return (
    <ol className="dial">
      <svg aria-hidden="true">
        <circle cx="0" cy={TOP + RADIUS} r={RADIUS} />
        <path d={notches.join('')} />
      </svg>
      {sessions.map((one, index) => {
        const { x, y } = at((index - top) * STEP);
        return (
          Math.abs(index - top) <= REACH && (
            <li
              key={one.session.id}
              data-played={one.done > 0}
              aria-current={one.current ? 'step' : undefined}
              style={{ left: `calc(50% + ${x}px)`, top: y }}
            >
              {/* Towards the center, away from the line that comes down. */}
              <Link href={`${root}/session?session=${one.session.id}`} style={{ translate: `${-0.09 * x}px` }}>
                <span>{one.session.name}</span>
                <small>{detail(one)}</small>
              </Link>
            </li>
          )
        );
      })}
    </ol>
  );
}
