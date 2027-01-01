import { RollResult } from '../characters/RollResult';
import { PlayersMap } from './PlayersMap';
import { QrCode } from './QrCode';
import type { RoomState } from './types';
import { t } from '../i18n';

/** The screen everyone looks at. It never shows what only the game master may know. */
export function CommonScreen({ room }: { room: RoomState }) {
  const { playing, screen, scene, map, picture, joinAddress, present, rolls, needsGameMaster, version } = room;
  const image = picture?.image ?? scene?.image;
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

  return (
    <main className={`common-game vg vg-screen${map ? ' over-map' : ''}`} onClick={fullScreen}>
      <h1 className="vg-name">{picture?.title ?? scene?.title ?? (playing || 'Viginti')}</h1>
      {map ? (
        <div className="map-frame">
          <PlayersMap map={map} />
        </div>
      ) : (
        <div className="vg-map">
          {image ? <img key={image} src={image} alt="" /> : <div className="vg-grid" />}
        </div>
      )}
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
          <RollResult key={roll.id} {...roll} />
        ))}
        <img src="/viginti.svg" alt="" />
      </aside>
    </main>
  );
}
