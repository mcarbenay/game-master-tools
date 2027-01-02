import { portraitOf } from './Medias';
import type { Media } from './types';

/** The portrait of a character, or the first letter of its name. */
export function Portrait({ name, medias, large = false }: { name: string; medias: Media[]; large?: boolean }) {
  const address = portraitOf(medias);
  const className = large ? 'square is-large' : 'square';
  return address ? (
    <img className={className} src={address} alt="" loading="lazy" />
  ) : (
    <span className={className} aria-hidden="true">
      {name.charAt(0).toUpperCase()}
    </span>
  );
}
