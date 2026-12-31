import { pagesTestIds } from '../features/pages/testIds';
import { pageRouteIds } from './pageRouteIds';
import { ProjectScreen } from './ProjectScreen';

// The Task boards list.
// TODO: replace the empty body with the screen.
export function TaskBoardsPage() {
  return (
    <ProjectScreen routeId={pageRouteIds.taskBoards} testId={pagesTestIds.taskBoardsPage}>
      {() => null}
    </ProjectScreen>
  );
}
