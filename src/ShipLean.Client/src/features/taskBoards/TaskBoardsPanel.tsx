import { Link } from 'react-router-dom';
import type { ProjectDto } from '@shiplean/core/api/projects';
import { postBoardOpenedFromItem } from '@shiplean/core/api/usageApi';
import { newItemPath } from '../../routes';
import { useTouchShell } from '../../touch/useTouchShell';
import { TaskBoardsList } from './TaskBoardsList';
import { TaskBoardsTable } from './TaskBoardsTable';
import { taskBoardsTestIds as ids } from './testIds';
import { useTaskBoards } from './useTaskBoards';

/** The Task boards page: every unfinished Feature's board, then the board of the work with no Feature. */
export function TaskBoardsPanel({ project }: { project: Pick<ProjectDto, 'id' | 'key'> }) {
  const query = useTaskBoards(project.id);
  const phone = useTouchShell().viewport === 'phone';
  // A failed refetch keeps the list on screen.
  if (query.data === undefined) {
    return query.isError ? (
      <div data-testid={ids.failed} role="alert" className="grid justify-items-start gap-2">
        <p className="m-0 text-alert">Could not load the task boards.</p>
        <button
          type="button"
          data-testid={ids.retry}
          className="btn touch:min-h-(--touch-target)"
          onClick={() => void query.refetch()}
        >
          Retry
        </button>
      </div>
    ) : null;
  }
  // Compared per week with the Task board links on a Feature's own page.
  const onOpenFeature = () =>
    void postBoardOpenedFromItem(project.id, 'taskBoards').catch(() => undefined);
  const List = phone ? TaskBoardsList : TaskBoardsTable;
  return (
    <div className="grid min-w-0 grid-cols-[minmax(0,1fr)] content-start gap-3">
      {query.data.features.length === 0 ? (
        <div
          data-testid={ids.empty}
          className="flex flex-wrap items-center gap-2 rounded-panel border border-edge bg-panel p-4"
        >
          <span>No Features to work on. Create a Feature and add stories to it.</span>
          <Link
            data-testid={ids.newFeature}
            to={newItemPath(project.key, 'feature')}
            className="btn-signal touch:min-h-(--touch-target)"
          >
            + New Feature
          </Link>
        </div>
      ) : null}
      <List projectKey={project.key} boards={query.data} onOpenFeature={onOpenFeature} />
    </div>
  );
}
