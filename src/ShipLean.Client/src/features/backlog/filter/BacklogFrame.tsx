import type { ReactNode } from 'react';
import type { ProjectDto } from '@shiplean/core/api/projects';
import { columnLabel } from '../../../components/estimate/columnLabel';
import { useEstimateUnit } from '../../../components/estimate/useEstimateUnit';
import { useSprintsEnabled } from '../../shell/useSprintsEnabled';
import { BACKLOG_COLUMNS, type BacklogColumnId } from '../backlogApi';
import { ReorderConflict } from '../drag/ReorderConflict';
import type { useReorder } from '../drag/useReorder';
import { EmptyBacklog } from '../list/EmptyBacklog';
import { backlogTestIds as ids } from '../testIds';
import { BacklogToolbar, type BacklogToolbarProps } from '../toolbar/BacklogToolbar';
import { shownOf, summarise } from '../toolbar/listSummary';
import type { BacklogRowDto } from '@shiplean/core/api/views';
import { FilterButton } from './FilterButton';
import { FilterPanel } from './FilterPanel';
import type { BacklogFilterState } from './useBacklogFilter';

/**
 * The frame the Stories backlog's list and tree modes share: the toolbar, the load and error states, the filter panel,
 * the banner that says moving is off while a filter is on, the conflict banner and the first-run state. The mode's own
 * table is `children`, given the columns to show.
 */
export function BacklogFrame({
  project,
  mode,
  state,
  reorder,
  movingOffText,
  rowCount,
  shownRows,
  quietBanner = false,
  banner,
  filtering: narrowed,
  options,
  search,
  keys,
  moreActions,
  sort,
  children,
}: {
  project: ProjectDto;
  mode: 'list' | 'tree';
  state: BacklogFilterState;
  reorder: ReturnType<typeof useReorder>;
  movingOffText: string;
  rowCount: number;
  // The rows the summary line counts (after any search, check queue or sort); the read's own rows when left out.
  shownRows?: readonly BacklogRowDto[];
  // At 900px and below a search alone leaves the moving-is-off banner out: the handles are already gone.
  quietBanner?: boolean;
  // At 900px and below: a strip the toolbar shows above the summary line (Stories List's Before-you-plan strip).
  banner?: ReactNode;
  // Whether the rows are narrowed by anything (a filter, a search, a check queue); the filter alone when left out.
  filtering?: boolean;
  // Extra toolbar controls, the toolbar's own slots. Tree mode gives none.
  options?: () => ReactNode;
  search?: () => ReactNode;
  keys?: () => ReactNode;
  // At 900px and below: the rows ⋯ More lists after the options, and the sort it shows with its clear.
  moreActions?: BacklogToolbarProps['moreActions'];
  sort?: BacklogToolbarProps['sort'];
  children: (columns: BacklogColumnId[]) => ReactNode;
}) {
  const { backlog, view, refused, criteria, lists } = state;
  const filtering = narrowed ?? state.filtering;
  const counted = shownRows ?? state.rows;
  const narrowedList = filtering || state.filtering;
  const unit = useEstimateUnit(project.id);
  const sprintsOn = useSprintsEnabled();
  const columnOptions = BACKLOG_COLUMNS.map((c) => ({
    ...c,
    label: columnLabel(c.id, c.label, unit),
  }));
  const toolbar = (
    <BacklogToolbar
      projectKey={project.key}
      level="stories"
      mode={mode}
      options={options}
      search={search}
      keys={keys}
      moreActions={moreActions}
      sort={sort}
      banner={banner}
      summary={summarise(counted, {
        one: 'item',
        many: 'items',
        withPoints: true,
        includeCompleted: state.includeCompleted,
        narrowed: narrowedList,
        whole: state.unfilteredCount,
        unit,
      })}
      triage={state.triage}
      onNewItem={() => state.setAdding(true)}
      includeCompleted={state.includeCompleted}
      onIncludeCompletedChange={state.setIncludeCompleted}
      columns={{
        // Without sprints there is no Sprint column. The saved choice stays for when they come back.
        options: columnOptions.filter((c) => sprintsOn || c.id !== 'sprint'),
        hidden: view.hidden,
        onChange: view.setHidden,
      }}
      filter={() => (
        <FilterButton
          criteria={criteria}
          open={state.filterOpen}
          onToggle={state.toggleFilter}
          onRemoveClause={(index) =>
            state.setCriteria({
              ...criteria,
              clauses: criteria.clauses.filter((_, i) => i !== index),
            })
          }
          lists={lists}
        />
      )}
    />
  );

  if ((backlog.isError && refused === null) || view.failed) {
    return (
      <section data-testid={ids.loadFailed} className="p-6">
        <h1 className="page-title">Could not load the backlog</h1>
        <p className="text-ink-muted">Reload the page to try again.</p>
      </section>
    );
  }
  if ((!backlog.isSuccess && refused === null) || !view.loaded) {
    return (
      <div data-testid={ids.loading} className="p-4 text-ink-muted">
        Loading the backlog
      </div>
    );
  }

  const firstRun = rowCount === 0 && project.nextItemNumber === 1 && !state.adding && !filtering;
  const columns = BACKLOG_COLUMNS.filter(
    (c) => (sprintsOn || c.id !== 'sprint') && !view.hidden.includes(c.id),
  ).map((c) => c.id);
  return (
    <div className="flex min-h-0 flex-1 flex-col">
      {toolbar}
      {state.filterOpen ? (
        <FilterPanel
          criteria={criteria}
          onChange={state.setCriteria}
          error={refused}
          lists={lists}
          onClose={state.toggleFilter}
          count={shownOf(counted, state.unfilteredCount)}
        />
      ) : null}
      {filtering && !quietBanner ? (
        <div
          data-testid={ids.dragOffBanner}
          role="status"
          className="flex-none border-b border-edge px-[var(--space-4)] py-1.5 text-[length:var(--text-sm)] touch:px-3"
          style={{ borderLeft: '3px solid var(--color-info)' }}
        >
          {movingOffText}
        </div>
      ) : null}
      {reorder.conflict ? (
        <ReorderConflict
          conflict={reorder.conflict}
          onUseMine={() => void reorder.useMine()}
          onKeepTheirs={() => void reorder.keepTheirs()}
        />
      ) : null}
      {firstRun ? (
        <EmptyBacklog
          projectKey={project.key}
          onCreate={() => state.setAdding(true)}
          noSprints={sprintsOn && lists.sprints?.length === 0}
        />
      ) : (
        children(columns)
      )}
    </div>
  );
}
