import { say } from '../characters/useSystem';
import { t } from '../i18n';
import type { TeamCharacter, TeamSummary } from './types';

/** The characters by group, in the order of the game system. Without any group, they form a single one, without a name. */
export function byGroup(team: TeamSummary, characters: TeamCharacter[]) {
  const known = team.groups.map(({ id, name }) => ({ id: id as string | null, name: say(name) }));
  const inNone = characters.filter((one) => !known.some((group) => group.id === one.group));
  return [
    ...known.map(({ id, name }) => ({ id, name, characters: characters.filter((one) => one.group === id) })),
    { id: null, name: characters.some((one) => !inNone.includes(one)) ? t`Sans groupe` : '', characters: inNone },
  ].filter((group) => group.characters.length > 0);
}
