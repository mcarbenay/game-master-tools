import { useEffect, useState, type CSSProperties } from 'react';
import { RollResult } from '../characters/RollResult';
import type { PublicRoll } from '../characters/types';
import { PlayersMap } from './PlayersMap';
import { QrCode } from './QrCode';
import type { RoomState } from './types';
import { t } from '../i18n';

/** Seconds a roll stays. The phones and the journal keep it. */
const ROLL_STAYS = 30;

/** The screen everyone looks at. It never shows what only the game master may know. */
export function CommonScreen({ room }: { room: RoomState }) {
  const { playing, screen, scene, map, picture, joinAddress, present, rolls, needsGameMaster, version } = room;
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
      {picture && <PictureCard key={picture.image} {...picture} />}
      {/* Timer and counters: their places, until they exist. */}
      <aside>
        <div className="vg-dial soon" aria-hidden="true">
          <strong>0:00</strong>
        </div>
        <div className="vg-counter soon" aria-hidden="true">
          <span>{t`Compteurs`}</span>
          <strong>0</strong>
        </div>
        {rolls.slice(0, 2).map((roll) => (
          <PassingRoll key={roll.id} roll={roll} />
        ))}
      </aside>
    </main>
  );
}

/** Someone or something the game master shows: a card in the corner, or large in the middle. */
function PictureCard({ title, image, focused }: NonNullable<RoomState['picture']>) {
  // The card takes the shape of its picture, known once it is loaded.
  const [ratio, setRatio] = useState<number | null>(null);
  return (
    <figure
      className={`picture-card${focused ? ' is-focused' : ''}`}
      style={{ '--ratio': ratio ?? 1, visibility: ratio ? 'visible' : 'hidden' } as CSSProperties}
    >
      <img src={image} alt={title} onLoad={({ currentTarget: it }) => setRatio(it.naturalWidth / it.naturalHeight)} />
      {/* Empty when the players do not know the name. */}
      {title && <figcaption className="vg-name">{title}</figcaption>}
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
