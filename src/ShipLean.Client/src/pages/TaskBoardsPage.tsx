import { pagesTestIds } from '../features/pages/testIds';
import { TaskBoardsPanel } from '../features/taskBoards/TaskBoardsPanel';
import { pageRouteIds } from './pageRouteIds';
import { ProjectScreen } from './ProjectScreen';

export function TaskBoardsPage() {
  return (
    <ProjectScreen routeId={pageRouteIds.taskBoards} testId={pagesTestIds.taskBoardsPage}>
      {(project) => <TaskBoardsPanel project={project} />}
    </ProjectScreen>
  );
}
