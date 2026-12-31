import type { Ambiance } from './api';

/** Every sound that the ambiance needs. */
export const soundsOf = ({ music, backgrounds, effectIds }: Ambiance) =>
  new Set([
    ...(music.mode === 'jouer' && music.mediaId ? [music.mediaId] : []),
    ...backgrounds.map((sound) => sound.mediaId),
    ...effectIds,
  ]);
