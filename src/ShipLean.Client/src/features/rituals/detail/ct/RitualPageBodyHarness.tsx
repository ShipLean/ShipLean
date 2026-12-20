import { useState } from 'react';
import { useQueryClient } from '@tanstack/react-query';
import type { ProjectDto } from '@shiplean/core/api/projects';
import { ritualKeys } from '../../ritualQueries';
import { RitualPageBody } from '../RitualPageBody';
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

// The body as RitualPage mounts it: inside the page's -m-4, the open run kept in state as the page keeps it in the address.
// `reread` reads the ritual again, as the ritualChanged event does.
export function RitualPageBodyHarness({
  ritualId,
  initialRunId,
}: {
  ritualId: string;
  initialRunId?: string;
}) {
  const [runId, setRunId] = useState(initialRunId);
  const [changes, setChanges] = useState<(string | undefined)[]>([]);
  const queryClient = useQueryClient();
  return (
    <div className="p-4">
      <div className="-m-4">
        <RitualPageBody
          project={project}
          ritualId={ritualId}
          runId={runId}
          onRunChange={(next) => {
            setChanges((all) => [...all, next]);
            setRunId(next);
          }}
        />
      </div>
      <output data-testid={harnessIds.runId}>{runId ?? ''}</output>
      <output data-testid={harnessIds.changes}>{JSON.stringify(changes)}</output>
      <button
        type="button"
        data-testid={harnessIds.reread}
        onClick={() => {
          void queryClient.invalidateQueries({
            queryKey: ritualKeys.one(project.id, ritualId),
            exact: true,
          });
        }}
      >
        reread
      </button>
    </div>
  );
}
