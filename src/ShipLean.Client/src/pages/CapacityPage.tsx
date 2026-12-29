import { Navigate, useLocation } from 'react-router-dom';
import { SprintHeader } from '../features/sprintHeader/SprintHeader';
import { pagesTestIds } from '../features/pages/testIds';
import { routePath } from '../routes';
import { CapacitySlot } from '../slots/CapacitySlot';
import { capacitySlots } from './capacitySlots';
import { pageRouteIds } from './pageRouteIds';
import { SprintScreen } from './SprintScreen';

export function CapacityPage() {
  return (
    <SprintScreen routeId={pageRouteIds.capacity} testId={pagesTestIds.capacityPage}>
      {(project, sprint, sprints) => {
        // No capacity in a project that estimates in tokens (SHIP-177 D18).
        if (project.estimateUnit === 'tokens') {
          return <ToBacklog projectKey={project.key} sprintId={sprint.id} />;
        }
        const slots = capacitySlots(project, sprint, sprints);
        return (
          <>
            <SprintHeader {...slots.header} />
            <CapacitySlot {...slots.capacity} />
          </>
        );
      }}
    </SprintScreen>
  );
}

// Replaces the address, so Back does not come here again; the query (an open item) goes along.
function ToBacklog({ projectKey, sprintId }: { projectKey: string; sprintId: string }) {
  const { search } = useLocation();
  const pathname = routePath('sprintBacklog', { key: projectKey, sprintId });
  return <Navigate to={{ pathname, search }} replace />;
}
