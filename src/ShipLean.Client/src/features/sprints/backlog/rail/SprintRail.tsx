import type { EstimateUnit } from '@shiplean/core/api/estimates';
import type { WorkItemDto } from '@shiplean/core/api/workItems';
import { useMe } from '../../../shell/useShellQueries';
import { useProjectMembers } from '../../../workItem/workItemApi';
import { sprintsTestIds as ids } from '../../testIds';
import type { SprintStory } from '../sprintStories';
import { InProgressNow } from './InProgressNow';
import { PointsByState } from './PointsByState';
import { railSummary } from './railSummary';
import { ReadyToPickUp } from './ReadyToPickUp';

interface SprintRailProps {
  projectId: string;
  stories: SprintStory[];
  unparented: WorkItemDto[];
  unit: EstimateUnit;
}

/** Beside the table: what is ready to pick up, who is on what, and, in a points project, the points by state category. */
export function SprintRail({ projectId, stories, unparented, unit }: SprintRailProps) {
  const members = useProjectMembers(projectId).data ?? [];
  const meId = useMe().data?.id;
  const summary = railSummary(stories, unparented, unit);
  return (
    <aside
      data-testid={ids.rail}
      className="grid w-64 flex-none content-start gap-4 rounded-md border border-edge bg-panel p-3"
    >
      <ReadyToPickUp ready={summary.ready} />
      <InProgressNow members={members} meId={meId} activeByUser={summary.activeByUser} />
      {summary.points ? <PointsByState points={summary.points} /> : null}
    </aside>
  );
}
