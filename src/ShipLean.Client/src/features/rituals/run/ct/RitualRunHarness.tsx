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
}: {
  canManage: boolean;
  height?: number;
}) {
  const client = useQueryClient();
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
      <div
        data-testid={runHarnessIds.scroller}
        className="overflow-auto"
        style={height === undefined ? undefined : { height }}
      >
        <RitualRunPanel
          project={project}
          ritualId={RITUAL_ID}
          runId={RUN_ID}
          canManage={canManage}
        />
      </div>
    </div>
  );
}
