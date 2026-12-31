import type { Story } from './useStory';

export function ScenarioPicker({ story }: { story: Story }) {
  if (story.scenarios.length < 2) return null;
  return (
    <select
      className="vg-input scenario-picker"
      aria-label="Scénario"
      value={story.scenario ?? ''}
      onChange={(event) => story.pickScenario(event.target.value)}
    >
      {story.scenarios.map((name) => (
        <option key={name}>{name}</option>
      ))}
    </select>
  );
}
