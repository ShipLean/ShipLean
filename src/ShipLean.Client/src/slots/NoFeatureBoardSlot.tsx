import { useMemo, useState } from 'react';
import type { ProjectDto } from '@shiplean/core/api/projects';
import type { NoFeatureBoardViewDto } from '@shiplean/core/api/views';
import { ApiRequestError } from '@shiplean/core/api/client';
import { ClosedFoldLine } from '../features/noFeatureBoard/ClosedFoldLine';
import { useNoFeatureBoard } from '../features/noFeatureBoard/noFeatureBoardApi';
import { NoFeatureBoardHeader } from '../features/noFeatureBoard/NoFeatureBoardHeader';
import { noFeatureBoardTestIds as boardIds } from '../features/noFeatureBoard/testIds';
import { pagesTestIds } from '../features/pages/testIds';
import { useSprintsEnabled } from '../features/shell/useSprintsEnabled';
import { AddStoryBox } from '../features/taskboard/grid/AddStoryBox';
import { faceCounts } from '../features/taskboard/grid/faceFilter';
import { StickyBarFrame } from '../features/taskboard/grid/StickyBarFrame';
import { TaskboardGrid } from '../features/taskboard/grid/TaskboardGrid';
import { TaskboardToolbar } from '../features/taskboard/grid/TaskboardToolbar';
import { useBoardPageState } from '../features/taskboard/grid/useBoardPageState';
import { useOpenCardSettings } from '../features/taskboard/grid/useOpenCardSettings';
import { TaskboardDnd } from '../features/taskboard/moves/TaskboardDnd';
import { useSetParentState, useTaskboardGrouping } from '../features/taskboard/taskboardApi';
import type { TaskboardScope } from '../features/taskboard/taskboardScope';
import { NotFoundState } from '../pages/NotFoundState';
import type { SheetAction } from '../touch/ActionSheet';

export interface NoFeatureBoardSlotProps {
  project: ProjectDto;
}

/** The board of the work with no Feature: the Taskboard's toolbar and grid over the loose stories, bugs and tasks. */
export function NoFeatureBoardSlot({ project }: NoFeatureBoardSlotProps) {
  const { query: board, scope } = useNoFeatureBoard(project.id);
  // A failed refetch keeps the board it has: the failure is only for a board that never loaded.
  if (board.data === undefined) {
    if (board.error instanceof ApiRequestError && board.error.code === 'not_found') {
      return <NotFoundState />;
    }
    return board.isError ? (
      <div data-testid={boardIds.loadFailed} role="alert" className="grid gap-2 p-4">
        <p className="m-0 text-alert">The No Feature board could not be loaded.</p>
        <button
          type="button"
          data-testid={boardIds.retry}
          className="btn-ghost justify-self-start touch:h-[var(--touch-target)]"
          onClick={() => void board.refetch()}
        >
          Try again
        </button>
      </div>
    ) : (
      <p data-testid={boardIds.loading} className="p-4 text-ink-muted">
        Loading the No Feature board…
      </p>
    );
  }
  return <LoadedBoard project={project} scope={scope} view={board.data} />;
}

function LoadedBoard({
  project,
  scope,
  view,
}: {
  project: ProjectDto;
  scope: TaskboardScope;
  view: NoFeatureBoardViewDto;
}) {
  const { loaded, grouping, setGrouping } = useTaskboardGrouping();
  const setState = useSetParentState(project.id, scope);
  const openCardSettings = useOpenCardSettings();
  const page = useBoardPageState(view);
  const sprintsOn = useSprintsEnabled();
  const [closedOpen, setClosedOpen] = useState(false);
  const closed = view.rows.filter((row) => row.parent?.state.category === 'completed').length;
  // Folded rows are not on screen, so Alt + an arrow must not send a card into one.
  const onScreen = useMemo(
    () =>
      closedOpen
        ? view
        : { ...view, rows: view.rows.filter((row) => row.parent?.state.category !== 'completed') },
    [view, closedOpen],
  );
  const more: SheetAction[] = [
    ...page.collapseActions,
    {
      id: 'card-settings',
      label: 'Card settings',
      hint: sprintsOn
        ? 'Shared with the Feature boards and sprint Taskboards'
        : 'Shared with the Feature boards',
      trailing: 'chevron',
      group: '',
      onSelect: openCardSettings,
    },
  ];

  return (
    <div data-testid={pagesTestIds.slotNoFeatureBoard}>
      <NoFeatureBoardHeader summary={view.summary} />
      <StickyBarFrame
        bar={
          <>
            <TaskboardToolbar
              grouping={grouping}
              onGroupingChange={setGrouping}
              people={page.people}
              faces={page.faces}
              faceCounts={faceCounts(view, grouping)}
              onFaceToggle={page.toggleFace}
              onFacesClear={page.clearFaces}
              more={more}
              moreLabel="No Feature board"
              onAddStory={page.openAdd}
            />
            {page.adding ? (
              <AddStoryBox
                projectId={project.id}
                scope={scope}
                destination="No Feature"
                onClose={page.closeAdd}
              />
            ) : null}
          </>
        }
      >
        {!loaded ? (
          <p data-testid={boardIds.loading} className="p-4 text-ink-muted">
            Loading the No Feature board…
          </p>
        ) : (
          <TaskboardDnd
            projectId={project.id}
            scope={scope}
            view={onScreen}
            grouping={grouping}
            me={page.me}
            onLanded={page.onLanded}
          >
            <TaskboardGrid
              projectKey={project.key}
              projectId={project.id}
              scope={scope}
              view={view}
              rows={view.rows}
              grouping={grouping}
              faces={page.faces}
              me={page.me}
              isCollapsed={page.isCollapsed}
              onToggle={page.onToggle}
              onSetState={(id, key, revision, stateId) =>
                setState.mutate({ id, key, revision, stateId })
              }
              label="No Feature board"
              closedFold={{
                open: closedOpen,
                line: (
                  <ClosedFoldLine
                    count={closed}
                    open={closedOpen}
                    onToggle={() => setClosedOpen(!closedOpen)}
                  />
                ),
              }}
            />
          </TaskboardDnd>
        )}
      </StickyBarFrame>
    </div>
  );
}
