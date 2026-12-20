import type { ProjectDto } from '@shiplean/core/api/projects';
import { RitualsHeader } from '../parts/RitualsHeader';
import { ritualsTestIds } from '../testIds';

// TODO: the Rituals table (design/screens/rituals.light.png): a row per ritual with its schedule, next run, last run and switch,
// the New ritual button (the header's `actions`), the zone note, the empty and blocked states, and the loading and error lines.
export function RitualsList({ project }: { project: ProjectDto }) {
  return (
    <div data-testid={ritualsTestIds.list} data-project-id={project.id}>
      <RitualsHeader title="Rituals" subtitle="Prompts an agent runs on a schedule" />
    </div>
  );
}
