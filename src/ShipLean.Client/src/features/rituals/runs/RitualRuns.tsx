import type { ProjectDto } from '@shiplean/core/api/projects';
import type { RitualDto } from '@shiplean/core/api/rituals';
import { ritualsTestIds } from '../testIds';

// TODO: the runs table of a ritual, 20 at a time, newest first, the open run under its row.
export function RitualRuns({
  project,
  ritual,
  runId,
}: {
  project: ProjectDto;
  ritual: RitualDto;
  runId: string | undefined;
  onRunChange: (runId: string | undefined) => void;
}) {
  return (
    <div
      data-testid={ritualsTestIds.runs}
      data-project-id={project.id}
      data-ritual-id={ritual.id}
      data-run-id={runId}
    />
  );
}
