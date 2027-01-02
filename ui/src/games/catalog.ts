import type { ComponentType } from 'react';
import type { Remote } from '../ambiance/useRemote';
import { BeloteSetup } from '../belote/BeloteSetup';
import type { ExtraGame, ExtrasState } from '../extras/types';
import { HorseSetup } from '../horses/HorseSetup';
import { language, locale, t } from '../i18n';
import type { RoomState } from '../people/types';
import { PokerSetup } from '../poker/PokerSetup';
import { TarotSetup } from '../tarot/TarotSetup';
import { YamsSetup } from '../yams/YamsSetup';

export interface SetupProps {
  room: RoomState;
  remote: Remote;
  /** The small picture of the game. */
  picture: string | null;
  onClose: () => void;
}

/** What presents a game before it is chosen. */
export interface GameSheet {
  key: string;
  name: string;
  minPlayers: number;
  maxPlayers: number;
  minAge: number | null;
  category: string | null;
  private: boolean;
  thumbnail: string | null;
  image: string | null;
  /** Markdown, or where to read it. */
  description: { text: string } | { address: string } | null;
  setup: { component: ComponentType<SetupProps> } | { packageId: string; game: ExtraGame };
}

const images = import.meta.glob<string>('./about/*.svg', { eager: true, query: '?url', import: 'default' });
const texts = import.meta.glob<string>('./about/*.md', { eager: true, query: '?raw', import: 'default' });

const builtIn = (
  key: string,
  name: string,
  category: string,
  minAge: number,
  [minPlayers, maxPlayers]: [number, number],
  component: ComponentType<SetupProps>,
): GameSheet => ({
  key,
  name,
  category,
  minAge,
  minPlayers,
  maxPlayers,
  private: false,
  thumbnail: images[`./about/${key}-small.svg`],
  image: images[`./about/${key}-wide.svg`],
  description: { text: texts[`./about/${key}.${language}.md`] },
  setup: { component },
});

const ownGames = [
  builtIn('belote', t`Belote`, 'cards', 10, [4, 4], BeloteSetup),
  builtIn('poker', t`Poker Texas Hold'em`, 'cards', 14, [2, 10], PokerSetup),
  builtIn('tarot', t`Tarot`, 'cards', 12, [4, 5], TarotSetup),
  builtIn('yams', t`Yams`, 'dice', 8, [1, 8], YamsSetup),
  builtIn('horses', t`Petits chevaux`, 'board', 5, [2, 4], HorseSetup),
];

const categories: Record<string, string> = { cards: t`Cartes`, dice: t`Dés`, board: t`Plateau`, party: t`Jeux d'ambiance` };

/** What a game says of its category may be unknown to this version of the table. */
export const categoryName = ({ category }: GameSheet) =>
  category && Object.hasOwn(categories, category) ? categories[category] : t`Autre`;

export function playersOf({ minPlayers, maxPlayers }: GameSheet) {
  if (minPlayers !== maxPlayers) return t`${minPlayers} à ${maxPlayers} joueurs`;
  return maxPlayers === 1 ? t`1 joueur` : t`${maxPlayers} joueurs`;
}

export const factsOf = (game: GameSheet) =>
  [playersOf(game), ...(game.minAge === null ? [] : [t`dès ${game.minAge} ans`])].join(', ');

/** The games of the table, then those of other applications. */
export const allGames = (extras: ExtrasState): GameSheet[] => [
  ...ownGames,
  ...extras.packages.flatMap(({ id: packageId, games }) =>
    games.map((game) => ({
      ...game,
      key: `${packageId}/${game.id}`,
      description: game.description ? { address: game.description } : null,
      setup: { packageId, game },
    })),
  ),
];

/** By category, in the order above, then by name. Those of unknown categories come last. */
export const byCategory = (games: GameSheet[]) =>
  [...Object.values(categories), t`Autre`]
    .map((name) => ({ name, games: games.filter((game) => categoryName(game) === name).sort((a, b) => a.name.localeCompare(b.name, locale)) }))
    .filter((group) => group.games.length > 0);
