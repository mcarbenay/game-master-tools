import { useEffect, useState, type CSSProperties } from 'react';
import { RollResult } from '../characters/RollResult';
import type { PublicRoll } from '../characters/types';
import { OVER_STAYS, TimerDial } from '../table/TimerDial';
import { PlayersMap } from './PlayersMap';
import { QrCode } from './QrCode';
import type { RoomState, ShownPicture } from './types';
import { t } from '../i18n';

/** Seconds a roll stays. The phones and the journal keep it. */
const ROLL_STAYS = 30;

/** The screen everyone looks at. It never shows what only the game master may know. */
export function CommonScreen({ room }: { room: RoomState }) {
  const { playing, screen, scene, map, pictures, timer, counters, joinAddress, present, rolls, needsGameMaster, version } = room;
  const image = scene?.image;
  const title = scene?.title ?? (playing || 'Viginti');
  const fullScreen = () => void document.documentElement.requestFullscreen?.().catch(() => {});

  if (playing !== null && screen === 'black') return <main className="common-black" aria-label={t`Écran noir`} />;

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

  // What is shown takes the whole screen. The rest lies over it, smaller.
  return (
    <main className={`common-game vg vg-screen${map || image ? ' is-filled' : ''}`} onClick={fullScreen}>
      {title && <h1 className="vg-name">{title}</h1>}
      {map ? (
        <div className="map-frame">
          <PlayersMap map={map} />
        </div>
      ) : (
        image && <img key={image} className="full-picture" src={image} alt="" />
      )}
      <PictureCards pictures={pictures} />
      <aside>
        {timer && <TimerDial timer={timer} hideAfter={OVER_STAYS} />}
        {counters.map(({ id, name, value }) => (
          <div key={id} className="vg-counter">
            <span>{name}</span>
            <strong>{value}</strong>
          </div>
        ))}
        {rolls.slice(0, 2).map((roll) => (
          <PassingRoll key={roll.id} roll={roll} />
        ))}
      </aside>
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

function PassingRoll({ roll }: { roll: PublicRoll }) {
  // From its first appearance here: later news of the room do not start the wait again.
  const [left] = useState(ROLL_STAYS - roll.age);
  const [shown, setShown] = useState(left > 0);
  useEffect(() => {
    const timer = window.setTimeout(() => setShown(false), left * 1000);
    return () => window.clearTimeout(timer);
  }, [left]);
  return shown ? <RollResult {...roll} /> : null;
}
