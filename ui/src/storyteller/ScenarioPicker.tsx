import type { Story } from './useStory';
import { t } from '../i18n';

export function ScenarioPicker({ story }: { story: Story }) {
  if (story.scenarios.length < 2) return null;
  return (
    <select
      className="vg-input scenario-picker"
      aria-label={t`Scénario`}
      value={story.scenario ?? ''}
      onChange={(event) => story.pickScenario(event.target.value)}
    >
      {story.scenarios.map((name) => (
        <option key={name}>{name}</option>
      ))}
    </select>
  );
}
