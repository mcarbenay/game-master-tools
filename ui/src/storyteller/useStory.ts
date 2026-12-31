import { useState } from 'react';
import type { AppState, Scene } from '../ambiance/types';
import { locale } from '../i18n';

/** Where the game stands in the scenario. */
export function useStory(state: AppState, scenes: Scene[]) {
  // Looking at another scenario lasts until the next scene of the story.
  const [picked, setPicked] = useState<{ name: string; during?: string } | null>(null);
  const current = scenes.find((s) => s.id === state.storySceneId && s.scenario !== null) ?? null;
  const scenarios = [...new Set(scenes.flatMap((s) => s.scenario ?? []))].sort((a, b) => a.localeCompare(b, locale));
  const chosen = scenarios.find((name) => name === picked?.name && picked.during === current?.id);
  const scenario = chosen ?? current?.scenario ?? scenarios[0] ?? null;

  return {
    /** The last scene of the scenario that was played. */
    current,
    scenarios,
    scenario,
    pickScenario: (name: string) => setPicked({ name, during: current?.id }),
    scenes: scenes.filter((s) => s.scenario !== null && s.scenario === scenario),
    /** Generic steps and general ambiances, for any moment. */
    generic: scenes.filter((s) => s.scenario === null),
  };
}

export type Story = ReturnType<typeof useStory>;
