import type { ProjectDto } from '@shiplean/core/api/projects';
import { ritualsTestIds } from '../testIds';

// TODO: one run's detail: its activities, the closing message, and for a run that waits for an answer the reply box and Stop
// (design/screens/ritual-run-question.light.png).
export function RitualRunPanel({
  project,
  ritualId,
  runId,
  canManage,
}: {
  project: ProjectDto;
  ritualId: string;
  runId: string;
  canManage: boolean;
}) {
  return (
    <div
      data-testid={ritualsTestIds.runPanel}
      data-project-id={project.id}
      data-ritual-id={ritualId}
      data-run-id={runId}
      data-can-manage={String(canManage)}
    />
  );
}
