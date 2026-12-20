import type { ProjectDto } from '@shiplean/core/api/projects';
import { RitualsHeader } from '../parts/RitualsHeader';
import { ritualsTestIds } from '../testIds';
import type { RitualStarterId } from '../ritualQueries';

// TODO: the new and edit form (design/screens/ritual-form.light.png): name, schedule picker, prompt, agent connection and the
// preview rail, with Cancel and Save as the header's `actions`.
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
    >
      <RitualsHeader title={ritualId === undefined ? 'New ritual' : 'Edit ritual'} />
    </div>
  );
}
