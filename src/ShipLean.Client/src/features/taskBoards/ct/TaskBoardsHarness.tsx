import type { ProjectDto } from '@shiplean/core/api/projects';
import { LocationProbe } from '../../board/ct/LocationProbe';
import { TaskBoardsPanel } from '../TaskBoardsPanel';

const project: Pick<ProjectDto, 'id' | 'key'> = { id: 'p1', key: 'SHIP' };

/** The panel with the address it leads to beside it. */
export function TaskBoardsHarness() {
  return (
    <>
      <TaskBoardsPanel project={project} />
      <LocationProbe />
    </>
  );
}
