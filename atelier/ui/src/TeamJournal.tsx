import { useState } from 'react';
import { gamesOf, type Game, type JournalLine } from './teams';
import { locale, t } from './i18n';

const day = new Intl.DateTimeFormat(locale, { weekday: 'long', day: 'numeric', month: 'long', year: 'numeric' });
const hour = new Intl.DateTimeFormat(locale, { timeStyle: 'short' });

interface Props {
  journal: JournalLine[];
  /** Only the games of this campaign. */
  campaignId?: string;
}

/** Who did what, and when, game by game. */
export function TeamJournal({ journal, campaignId }: Props) {
  const [notesOnly, setNotesOnly] = useState(false);
  const games = gamesOf(journal).filter((game) => !campaignId || game.start?.campaignId === campaignId);

  return (
    <>
      <label className="check">
        <input type="checkbox" checked={notesOnly} onChange={(event) => setNotesOnly(event.target.checked)} />
        {t`Seulement les notes`}
      </label>
      {games.length === 0 && <p className="quiet">{t`Aucune partie pour l’instant.`}</p>}
      {games.map((game, index) => (
        <details key={game.start?.id ?? 'before'} className="game" open={index === 0}>
          <GameTitle game={game} withCampaign={!campaignId} />
          <ul>
            {game.lines
              .filter((line) => !notesOnly || line.kind === 'note')
              .map((line) => (
                <li key={line.id} className={line.kind === 'note' ? 'is-note' : undefined}>
                  <time className="quiet" dateTime={line.at}>
                    {hour.format(new Date(line.at))}
                  </time>
                  <Line line={line} />
                </li>
              ))}
          </ul>
        </details>
      ))}
    </>
  );
}

function GameTitle({ game: { start, lines }, withCampaign }: { game: Game; withCampaign: boolean }) {
  const at = (start ?? lines[0]).at;
  const title = start && [withCampaign && start.text, start.session].filter(Boolean).join(', ');
  return (
    <summary>
      <strong>{day.format(new Date(at))}</strong>
      {title && <span>{title}</span>}
      {start?.present && start.present.length > 0 && <span className="quiet">{t`À table : ${start.present.join(', ')}`}</span>}
    </summary>
  );
}

function Line({ line: { kind, text, who, secret, reading, before, after } }: { line: JournalLine }) {
  switch (kind) {
    case 'scene':
      return <div>{t`Scène « ${text} »`}</div>;
    case 'roll':
      return (
        <div>
          <strong>{who}</strong>, {text} : {[reading?.total, reading?.verdict, reading?.dice && t`dés ${reading.dice.map((die) => die.face).join(' ')}`, reading?.expected, reading?.note].filter(Boolean).join(', ')}
        </div>
      );
    case 'gauge':
      return (
        <div>
          <strong>{who}</strong>, {text} : {before} → {after}
        </div>
      );
    default:
      return (
        <div>
          <strong>{who}</strong>
          {secret && <span className="quiet"> {t`(pour le MJ seul)`}</span>}
          <p>{text}</p>
        </div>
      );
  }
}
