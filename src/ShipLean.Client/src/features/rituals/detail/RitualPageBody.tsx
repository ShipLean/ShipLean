import type { ProjectDto } from '@shiplean/core/api/projects';
import { ritualsTestIds } from '../testIds';

// TODO: one ritual (design/screens/ritual.light.png): the switch, Run now and Edit, the runs, the prompt and the rail.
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
  return (
    <div
      data-testid={ritualsTestIds.pageBody}
      data-project-id={project.id}
      data-ritual-id={ritualId}
      data-run-id={runId}
    />
  );
}
