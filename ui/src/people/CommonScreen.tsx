import { useEffect, useRef, useState, type CSSProperties } from 'react';
import { RollResult } from '../characters/RollResult';
import type { PublicRoll } from '../characters/types';
import { DiceColumns, type Column } from '../dice/DiceColumns';
import { OVER_STAYS, TimerDial } from '../table/TimerDial';
import { PlayersMap } from './PlayersMap';
import { QrCode } from './QrCode';
import { TurnOrder } from './TurnOrder';
import type { MapMarks, RoomState, ShownPicture } from './types';
import { BeloteCommonScreen } from '../belote/BeloteCommonScreen';
import { TarotCommonScreen } from '../tarot/TarotCommonScreen';
import { HorseCommonScreen } from '../horses/HorseCommonScreen';
import { ExtraCommonScreen } from '../extras/ExtraScreen';
import type { ExtraView } from '../extras/types';
import { PokerCommonScreen } from '../poker/PokerCommonScreen';
import { YamsCommonScreen } from '../yams/YamsCommonScreen';
import { t } from '../i18n';

/** Seconds a roll stays. The phones and the journal keep it. */
const ROLL_STAYS = 30;
const MAX_COLUMNS = 6;

/** The screen everyone looks at. It never shows what only the game master may know. */
export function CommonScreen({ room, view, marks }: { room: RoomState; view: ExtraView | null; marks: MapMarks }) {
  const { playing, screen, scene, map, pictures, timer, counters, joinAddress, present, rolls, needsGameMaster, version } = room;
  // A television that slept may lose what it drew: the dice start over, then give way to plain numbers.
  const [failures, setFailures] = useState(0);
  const flat = failures >= 3;
  const columns = useColumns(rolls);
  const image = scene?.image;
  const title = scene?.title ?? (playing || 'Viginti');
  const fullScreen = () => void document.documentElement.requestFullscreen?.().catch(() => {});

  if (playing !== null && screen === 'black') return <main className="common-black" aria-label={t`Écran noir`} />;

  if (room.locked) {
    return (
      <main className="common vg vg-screen" onClick={fullScreen}>
        <img className="common-logo" src="/viginti.svg" alt="Viginti" />
        <QrCode text={joinAddress} label={t`QR code pour ouvrir la table`} />
        <p>
          {t`La table est verrouillée. Scanne ce code pour entrer celui de la table.`}
          <br />
          <span className="vg-quiet">{joinAddress.replace(/^http:\/\/|\/$/g, '')}</span>
        </p>
      </main>
    );
  }

  if (playing === null || screen === 'join') {
    return (
      <main className="common vg vg-screen" onClick={fullScreen}>
        <img className="common-logo" src="/viginti.svg" alt="Viginti" />
        <QrCode text={joinAddress} label={t`QR code pour rejoindre la table`} />
        <p>
          {needsGameMaster ? t`MJ, scanne ce code avec ta tablette.` : t`Scanne ce code pour rejoindre la table.`}
          <br />
          <span className="vg-quiet">{joinAddress.replace(/^http:\/\/|\/$/g, '')}</span>
        </p>
        {present.length > 0 && <p>{t`À table : ${present.join(', ')}`}</p>}
        <p className="vg-quiet version">{t`Version ${version}`}</p>
      </main>
    );
  }

  if (room.belote) return <BeloteCommonScreen belote={room.belote} joinAddress={joinAddress} onClick={fullScreen} />;
  if (room.tarot) return <TarotCommonScreen tarot={room.tarot} joinAddress={joinAddress} onClick={fullScreen} />;
  if (room.horses) return <HorseCommonScreen horses={room.horses} joinAddress={joinAddress} onClick={fullScreen} />;
  if (room.extra) return <ExtraCommonScreen extra={room.extra} view={view} onClick={fullScreen} />;
  if (room.poker) return <PokerCommonScreen poker={room.poker} joinAddress={joinAddress} onClick={fullScreen} />;
  if (room.yams) return <YamsCommonScreen yams={room.yams} joinAddress={joinAddress} onClick={fullScreen} />;

  // What is shown takes the whole screen. The rest lies over it, smaller.
  return (
    <main className={`common-game vg vg-screen${map || image ? ' is-filled' : ''}`} onClick={fullScreen}>
      {title && <h1 className="vg-name">{title}</h1>}
      {map ? (
        <div className="map-frame">
          <PlayersMap map={map} marks={marks} />
        </div>
      ) : (
        image && <img key={image} className="full-picture" src={image} alt="" />
      )}
      <PictureCards pictures={pictures} />
      <aside>
        {timer && <TimerDial timer={timer} hideAfter={OVER_STAYS} />}
        {map?.fight && <TurnOrder map={map} />}
        {counters.map(({ id, name, value }) => (
          <div key={id} className="vg-counter">
            <span>{name}</span>
            <strong>{value}</strong>
          </div>
        ))}
        {flat && columns.slice(-2).map(({ roll }) => <RollResult key={roll.id} {...roll} />)}
      </aside>
      {!flat && <DiceColumns key={failures} columns={columns} onFailure={() => setFailures((count) => count + 1)} />}
    </main>
  );
}

/** Those the game master shows: a hand of cards half out of the screen. One of them may come large to the middle. */
function PictureCards({ pictures }: { pictures: ShownPicture[] }) {
  const middle = (pictures.length - 1) / 2;
  return pictures.map(({ id, ...picture }, index) => (
    // From -1, the leftmost, to 1.
    <PictureCard key={id} {...picture} place={index - middle} side={middle && (index - middle) / middle} count={pictures.length} />
  ));
}

interface PictureCardProps extends Omit<ShownPicture, 'id'> {
  /** In cards, from the middle of the hand. */
  place: number;
  side: number;
  count: number;
}

function PictureCard({ title, image, focused, place, side, count }: PictureCardProps) {
  // Large, the card takes the shape of its picture, known once it is loaded.
  const [ratio, setRatio] = useState<number | null>(null);
  const spread = Math.min(1, (count - 1) / 4);
  const style = {
    '--ratio': ratio ?? 1,
    '--place': place,
    '--gaps': Math.max(1, count - 1),
    '--turn': `${side * spread * 12}deg`,
    '--drop': side * side * spread,
    visibility: ratio ? 'visible' : 'hidden',
  } as CSSProperties;
  return (
    <figure className={`picture-card${focused ? ' is-focused' : ''}`} style={style}>
      {title && <figcaption className="vg-name">{title}</figcaption>}
      <img src={image} alt={title} onLoad={({ currentTarget: it }) => setRatio(it.naturalWidth / it.naturalHeight)} />
    </figure>
  );
}

/** The last roll of each thrower, for a while. A column keeps its place as long as it is there. */
function useColumns(rolls: PublicRoll[]): Column[] {
  // From their first appearance here: later news of the room do not start the wait again.
  const [shown, setShown] = useState<Column[]>([]);
  const seen = useRef(new Set<string>());

  useEffect(() => {
    const now = performance.now();
    const fresh = rolls.filter((roll) => !seen.current.has(roll.id) && roll.age < ROLL_STAYS).reverse();
    seen.current = new Set(rolls.map((roll) => roll.id));
    if (fresh.length === 0) return;
    setShown((before) => {
      const next = before.filter((one) => one.since > now - ROLL_STAYS * 1000);
      for (const roll of fresh) {
        const entry = { roll, since: now - roll.age * 1000 };
        const place = next.findIndex((one) => one.roll.who === roll.who);
        if (place >= 0) next[place] = entry;
        else next.push(entry);
      }
      return next.slice(-MAX_COLUMNS);
    });
  }, [rolls]);

  useEffect(() => {
    if (shown.length === 0) return;
    const timer = window.setTimeout(
      () => setShown((before) => before.filter((one) => one.since > performance.now() - ROLL_STAYS * 1000)),
      Math.max(0, Math.min(...shown.map((one) => one.since)) + ROLL_STAYS * 1000 - performance.now()) + 50,
    );
    return () => window.clearTimeout(timer);
  }, [shown]);

  return shown;
}
