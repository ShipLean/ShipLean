import type { SprintRef, UserRef } from '@shiplean/core/api/refs';
import type { TaskboardRowDto } from '@shiplean/core/api/views';
import { StateDot } from '../../../components/StateDot';
import { PersonRow } from '../rows/PersonRow';
import { StoryRow } from '../rows/StoryRow';
import type { TaskboardGrouping } from '../taskboardApi';
import type { TaskboardGridView } from '../taskboardGridView';
import type { TaskboardScope } from '../taskboardScope';
import type { ClosedFold } from './closedFold';
import { taskboardTestIds as ids } from '../testIds';
import { passesFaces, UNASSIGNED_FACE } from './faceFilter';
import { gridColumns, gridMinWidth } from './gridColumns';
import { TaskboardPhoneGrid } from './phone/TaskboardPhoneGrid';
import { useTouchShell } from '../../../touch/useTouchShell';

/** The column headers and the rows of one grouping; at 900px and below the phone state pager. It sits inside a TaskboardDnd. */
export function TaskboardGrid({
  projectKey,
  projectId,
  scope,
  view,
  rows,
  grouping,
  faces,
  me,
  isCollapsed,
  onToggle,
  onSetState,
  label = 'Taskboard',
  closedFold,
}: {
  projectKey: string;
  projectId: string;
  scope: TaskboardScope;
  view: TaskboardGridView;
  /** The story rows this grid draws: all of `view.rows`, or a subset (a section of the Feature board). The column counts are theirs. */
  rows: (TaskboardRowDto & { sprint?: SprintRef | null })[];
  grouping: TaskboardGrouping;
  faces: ReadonlySet<string>;
  me: UserRef | undefined;
  isCollapsed: (rowId: string, completed: boolean) => boolean;
  onToggle: (rowId: string, completed: boolean) => void;
  onSetState: (parentId: string, key: string, revision: number, stateId: string) => void;
  /** The grid's accessible name; a page with several grids gives each its own. */
  label?: string;
  /** Folds the closed stories and bugs behind one line. The column counts still count them. */
  closedFold?: ClosedFold;
}) {
  const { touch } = useTouchShell();
  if (touch) {
    return (
      <TaskboardPhoneGrid
        projectKey={projectKey}
        projectId={projectId}
        scope={scope}
        view={view}
        sections={[{ id: 'all', band: null, closed: false, rows }]}
        grouping={grouping}
        faces={faces}
        me={me}
        isCollapsed={isCollapsed}
        onToggle={onToggle}
        onSetState={onSetState}
        label={label}
        closedFold={closedFold}
      />
    );
  }
  // The face filter works on the loaded view: it is the same GET's data and the endpoint has no assignee filter.
  const shownIn = (stateId: string) =>
    (grouping === 'stories' ? rows : view.peopleRows)
      .flatMap((row) => row.cells)
      .filter((cell) => cell.stateId === stateId)
      .flatMap((cell) => cell.tasks)
      .filter((card) => passesFaces(card, faces)).length;
  const firstClosed = rows.findIndex((row) => row.parent?.state.category === 'completed');
  return (
    <>
      <div
        data-testid={ids.grid}
        role="grid"
        aria-label={label}
        style={{ minWidth: gridMinWidth(view.columns.length) }}
      >
        <div
          className="sticky top-[var(--sticky-bar-height,0px)] z-10 grid bg-panel text-[length:var(--text-sm)]"
          style={{ gridTemplateColumns: gridColumns(view.columns.length) }}
        >
          <div className="px-2 py-2 text-[length:var(--text-xs)] text-ink-muted">
            {grouping === 'stories' ? 'Story / bug' : 'Person'}
          </div>
          {view.columns.map((column) => (
            <div
              key={column.state.id}
              data-testid={ids.columnHeader}
              className="flex gap-2 px-2 py-2"
            >
              <StateDot category={column.state.category} name={column.state.name} />
              <span data-testid={ids.columnCount} className="text-ink-muted">
                {shownIn(column.state.id)}
              </span>
            </div>
          ))}
        </div>
        {grouping === 'stories'
          ? rows.flatMap((row, index) => {
              const completed = row.parent?.state.category === 'completed';
              const id = row.parent?.id ?? 'unparented';
              const node = (
                <StoryRow
                  key={id}
                  projectKey={projectKey}
                  projectId={projectId}
                  scope={scope}
                  row={row}
                  columns={view.columns}
                  parentStates={view.parentStates}
                  view={view}
                  faces={faces}
                  collapsed={isCollapsed(id, completed)}
                  onToggle={() => onToggle(id, completed)}
                  onSetState={(stateId) =>
                    row.parent &&
                    onSetState(row.parent.id, row.parent.key, row.parent.revision, stateId)
                  }
                />
              );
              if (!closedFold) return [node];
              const shown = completed && !closedFold.open ? [] : [node];
              return index === firstClosed
                ? [
                    <div key="closed-fold" role="row" className="border-t border-edge">
                      <div role="gridcell" className="px-2 py-1">
                        {closedFold.line}
                      </div>
                    </div>,
                    ...shown,
                  ]
                : shown;
            })
          : view.peopleRows
              .filter((row) => faces.size === 0 || faces.has(row.person?.id ?? UNASSIGNED_FACE))
              .map((row) => (
                <PersonRow
                  key={row.person?.id ?? 'unassigned'}
                  row={row}
                  columns={view.columns}
                  view={view}
                  faces={faces}
                  meId={me?.id}
                />
              ))}
      </div>
    </>
  );
}
