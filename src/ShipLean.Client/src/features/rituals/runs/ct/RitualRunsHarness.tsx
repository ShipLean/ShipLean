import { StrictMode, useState } from 'react';
import { useQueryClient } from '@tanstack/react-query';
import type { ProjectDto } from '@shiplean/core/api/projects';
import type { RitualDto } from '@shiplean/core/api/rituals';
import { ritualKeys } from '../../ritualQueries';
import { RitualRuns } from '../RitualRuns';
import { harnessIds } from './harnessIds';

const project: ProjectDto = {
  id: 'p1',
  key: 'SHIP',
  name: 'Storefront',
  description: '',
  role: 'admin',
  memberCount: 5,
  workingDays: [1, 2, 3, 4, 5],
  velocityWindow: 3,
  velocityOverride: null,
  nextItemNumber: 184,
};

// The card as the page mounts it, the run kept in state as the page keeps it in the address. `reread` reads the runs and the
// open run again, as the ritualChanged event does. `strict` mounts twice, as the app does in development.
export function RitualRunsHarness({
  ritual,
  initialRunId,
  strict = false,
}: {
  ritual: RitualDto;
  initialRunId?: string;
  strict?: boolean;
}) {
  const card = <Card ritual={ritual} initialRunId={initialRunId} />;
  return strict ? <StrictMode>{card}</StrictMode> : card;
}

function Card({ ritual, initialRunId }: { ritual: RitualDto; initialRunId?: string }) {
  const [runId, setRunId] = useState(initialRunId);
  const [changes, setChanges] = useState<(string | undefined)[]>([]);
  const queryClient = useQueryClient();
  return (
    <div className="p-4">
      <RitualRuns
        project={project}
        ritual={ritual}
        runId={runId}
        onRunChange={(next) => {
          setChanges((all) => [...all, next]);
          setRunId(next);
        }}
      />
      <output data-testid={harnessIds.runId}>{runId ?? ''}</output>
      <output data-testid={harnessIds.changes}>{JSON.stringify(changes)}</output>
      <button
        type="button"
        data-testid={harnessIds.reread}
        onClick={() => {
          void queryClient.invalidateQueries({
            queryKey: ritualKeys.runs(project.id, ritual.id),
            exact: true,
          });
          if (runId !== undefined) {
            void queryClient.invalidateQueries({
              queryKey: ritualKeys.run(project.id, ritual.id, runId),
              exact: true,
            });
          }
        }}
      >
        reread
      </button>
    </div>
  );
}
