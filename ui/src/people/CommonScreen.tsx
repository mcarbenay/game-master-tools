import { QrCode } from './QrCode';
import type { RoomState } from './types';

/** The screen everyone looks at. It never shows what only the game master may know. */
export function CommonScreen({ room }: { room: RoomState }) {
  const { playing, screen, scene, joinAddress, present, needsGameMaster } = room;
  const fullScreen = () => void document.documentElement.requestFullscreen?.().catch(() => {});

  if (playing !== null && screen === 'black') return <main className="common-black" aria-label="Écran noir" />;

  if (playing === null || screen === 'join') {
    return (
      <main className="common vg vg-screen" onClick={fullScreen}>
        <img className="common-logo" src="/viginti.svg" alt="Viginti" />
        <QrCode text={joinAddress} label="QR code pour rejoindre la table" />
        <p>
          {needsGameMaster ? 'MJ, scanne ce code avec ta tablette.' : 'Scanne ce code pour rejoindre la table.'}
          <br />
          <span className="vg-quiet">{joinAddress.replace(/^http:\/\/|\/$/g, '')}</span>
        </p>
        {present.length > 0 && <p>À table : {present.join(', ')}</p>}
      </main>
    );
  }

  return (
    <main className="common vg vg-screen" onClick={fullScreen}>
      {scene ? (
        <>
          <h1 className="vg-name">{scene.title}</h1>
          {scene.image && <img key={scene.image} className="common-picture" src={scene.image} alt="" />}
        </>
      ) : (
        <>
          <img className="common-logo" src="/viginti.svg" alt="Viginti" />
          {playing && <h1 className="vg-name">{playing}</h1>}
        </>
      )}
    </main>
  );
}
