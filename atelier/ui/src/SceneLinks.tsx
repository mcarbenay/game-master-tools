import { Link } from 'wouter';
import type { Scene } from './api';
import { sceneAddress } from './scenario';
import { t } from './i18n';

export function SceneLinks({ scenes, root }: { scenes: Scene[]; root: string }) {
  return (
    <div className="cited">
      <h2>{t`Scènes`}</h2>
      {scenes.length === 0 && <span className="quiet">{t`Aucune pour l’instant`}</span>}
      {scenes.map((scene) => (
        <Link key={scene.id} href={sceneAddress(root, scene)}>
          {scene.name}
        </Link>
      ))}
    </div>
  );
}
