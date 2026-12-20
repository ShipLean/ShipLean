import { useState } from 'react';
import { useQueryClient } from '@tanstack/react-query';
import type { ProjectDto } from '@shiplean/core/api/projects';
import { ritualKeys } from '../../ritualQueries';
import { RitualRunPanel } from '../RitualRunPanel';
import { runHarnessIds } from './harnessIds';
import { RUN_ID, RITUAL_ID } from './runFixtures';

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

// The panel as a run's row opens it: in a box of its own that scrolls, with a button that reads the run again the way a
// ritualChanged event does.
export function RitualRunHarness({
  canManage,
  height,
  otherRunId,
}: {
  canManage: boolean;
  height?: number;
  /** A second run the "switch" button opens instead, to check that nothing typed moves from one run to the other. */
  otherRunId?: string;
}) {
  const client = useQueryClient();
  const [runId, setRunId] = useState(RUN_ID);
  return (
    <div className="p-3">
      <button
        type="button"
        data-testid={runHarnessIds.refetch}
        onClick={() =>
          void client.invalidateQueries({
            queryKey: ritualKeys.run(project.id, RITUAL_ID, RUN_ID),
            exact: true,
          })
        }
      >
        refetch
      </button>
      {otherRunId === undefined ? null : (
        <button
          type="button"
          data-testid={runHarnessIds.switch}
          onClick={() => setRunId((current) => (current === RUN_ID ? otherRunId : RUN_ID))}
        >
          switch
        </button>
      )}
      <div
        data-testid={runHarnessIds.scroller}
        className="overflow-auto"
        style={height === undefined ? undefined : { height }}
      >
        <RitualRunPanel
          project={project}
          ritualId={RITUAL_ID}
          runId={runId}
          canManage={canManage}
        />
      </div>
    </div>
  );
}
