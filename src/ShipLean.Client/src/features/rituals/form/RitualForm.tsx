import type { ProjectDto } from '@shiplean/core/api/projects';
import { ritualsTestIds } from '../testIds';
import type { RitualStarterId } from '../ritualQueries';

// TODO: the new and edit form (design/screens/ritual-form.light.png): name, schedule picker, prompt, agent connection, the
// preview rail and the Cancel and Save buttons.
export function RitualForm({
  project,
  ritualId,
  starter,
}: {
  project: ProjectDto;
  ritualId: string | undefined;
  starter: RitualStarterId | undefined;
}) {
  return (
    <div
      data-testid={ritualsTestIds.form}
      data-project-id={project.id}
      data-ritual-id={ritualId}
      data-starter={starter}
    />
  );
}
