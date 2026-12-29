import { useMemo, useState } from 'react';
import type { ProjectDto } from '@shiplean/core/api/projects';
import { useEstimateUnit } from '../../../components/estimate/useEstimateUnit';
import type { NewItemKind } from '../../../routes';
import { useNewItemFromLink } from '../useNewItemFromLink';
import { FilterButton } from '../filter/FilterButton';
import { FilterPanel } from '../filter/FilterPanel';
import { NewFeatureDialog } from '../newFeature/NewFeatureDialog';
import { backlogTestIds as ids } from '../testIds';
import { BacklogToolbar } from '../toolbar/BacklogToolbar';
import { columnsIn, type LevelBacklogLevel, type LevelColumnId } from './levelColumns';
import { LevelTable } from './LevelTable';
import { LevelTree } from './LevelTree';
import { BacklogSearchBox } from '../search/BacklogSearchBox';
import { BulkRunProvider } from '../bulk/BulkRunProvider';
import { useBacklogSearch } from '../search/useBacklogSearch';
import { useTouchShell } from '../../../touch/useTouchShell';
import { useColumnSort } from '../sort/useColumnSort';
import { shownOf, summarise } from '../toolbar/listSummary';
import { useLevelBacklog } from './useLevelBacklog';

const FEATURE_KINDS: readonly NewItemKind[] = ['feature'];
const EPIC_KINDS: readonly NewItemKind[] = ['epic'];
const FEATURE_MODES = ['list', 'tree'] as const;

// The Features or Epics backlog: the shared toolbar (with the level picker), the filter, and one row per Feature or Epic
// with its progress, points and, on Epics, its Features count. Features also have Tree mode (the List · Tree switch); Epics are
// always a list.
export function LevelBacklog({
  project,
  level,
  mode = 'list',
}: {
  project: ProjectDto;
  level: LevelBacklogLevel;
  mode?: 'list' | 'tree';
}) {
  const state = useLevelBacklog(project, level, mode);
  const [newFeatureOpen, setNewFeatureOpen] = useState(false);
  useNewItemFromLink(level === 'features' ? FEATURE_KINDS : EPIC_KINDS, (kind) => {
    if (kind === 'feature') setNewFeatureOpen(true);
    else state.setAdding(true);
  });
  const { backlog, view, refused, criteria, lists } = state;
  const specs = columnsIn(state.specs, useEstimateUnit(project.id));
  const columns = state.specs.filter((c) => !view.hidden.includes(c.id)).map((c) => c.id);
  const { touch } = useTouchShell();
  const search = useBacklogSearch();
  const searched = useMemo(() => search.apply(state.rows), [search, state.rows]);
  const sort = useColumnSort(
    project.id,
    level === 'features' ? 'featuresBacklog' : 'epicsBacklog',
    searched,
    columns,
  );
  const sortColumn = specs.find((c) => c.id === sort.sort?.column);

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

  return (
    <BulkRunProvider projectId={project.id} queryKey={state.queryKey}>
      <div className="flex min-h-0 flex-1 flex-col">
        <BacklogToolbar
          projectKey={project.key}
          level={level}
          mode={mode}
          modes={level === 'features' ? FEATURE_MODES : []}
          triage={state.triage}
          onNewItem={() => (level === 'features' ? setNewFeatureOpen(true) : state.setAdding(true))}
          newItemLabel={level === 'features' ? '+ New Feature' : '+ New Epic'}
          includeCompleted={state.includeCompleted}
          onIncludeCompletedChange={state.setIncludeCompleted}
          // Search is offered in ⋯ More at touch only; above 900px these backlogs have none.
          search={touch ? () => <BacklogSearchBox search={search} /> : undefined}
          sort={
            sort.sort
              ? {
                  label: `${sortColumn?.label ?? sort.sort.column}, ${sort.sort.direction === 'asc' ? 'ascending' : 'descending'}`,
                  onClear: sort.clear,
                }
              : undefined
          }
          summary={summarise(sort.rows, {
            one: level === 'features' ? 'Feature' : 'Epic',
            many: level === 'features' ? 'Features' : 'Epics',
            withPoints: false,
            includeCompleted: state.includeCompleted,
            narrowed: state.filtering || search.active,
            whole: state.unfilteredCount,
          })}
          columns={{ options: specs, hidden: view.hidden, onChange: view.setHidden }}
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
        {state.filterOpen ? (
          <FilterPanel
            criteria={criteria}
            onChange={state.setCriteria}
            error={refused}
            lists={lists}
            onClose={state.toggleFilter}
            count={shownOf(sort.rows, state.unfilteredCount)}
          />
        ) : null}
        {mode === 'tree' ? (
          <LevelTree
            rows={searched}
            columns={columns as LevelColumnId[]}
            specs={specs}
            projectKey={project.key}
            filtered={state.filtering || search.active}
          />
        ) : (
          <LevelTable
            rows={sort.rows}
            columns={columns as LevelColumnId[]}
            specs={specs}
            level={level}
            projectId={project.id}
            projectKey={project.key}
            adding={state.adding}
            onCloseAdd={() => state.setAdding(false)}
            filtered={state.filtering || search.active}
            sort={sort.sort}
            onSort={sort.onSort}
          />
        )}
        {newFeatureOpen ? (
          <NewFeatureDialog project={project} onClose={() => setNewFeatureOpen(false)} />
        ) : null}
      </div>
    </BulkRunProvider>
  );
}
