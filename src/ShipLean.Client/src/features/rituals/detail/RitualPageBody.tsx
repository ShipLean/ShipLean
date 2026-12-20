import type { ProjectDto } from '@shiplean/core/api/projects';
import { RitualsHeader } from '../parts/RitualsHeader';
import { useRitual } from '../ritualQueries';
import { ritualsTestIds } from '../testIds';

// TODO: one ritual (design/screens/ritual.light.png): the switch (the header's `beside`), Run now and Edit (its `actions`), the
// runs, the prompt and the rail.
export function RitualPageBody({
  project,
  ritualId,
  runId,
}: {
  project: ProjectDto;
  ritualId: string;
  runId: string | undefined;
  onRunChange: (runId: string | undefined) => void;
}) {
  const ritual = useRitual(project.id, ritualId).data;
  return (
    <div
      data-testid={ritualsTestIds.pageBody}
      data-project-id={project.id}
      data-ritual-id={ritualId}
      data-run-id={runId}
    >
      {ritual === undefined ? null : <RitualsHeader title={ritual.name} />}
    </div>
  );
}
