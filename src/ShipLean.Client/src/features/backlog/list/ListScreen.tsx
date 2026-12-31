import { useMemo } from 'react';
import type { ProjectDto } from '@shiplean/core/api/projects';
import { columnLabel } from '../../../components/estimate/columnLabel';
import { useEstimateUnit } from '../../../components/estimate/useEstimateUnit';
import { isStoryLevel } from '@shiplean/core/api/workItemTypes';
import { NEW_ITEM_KINDS, type NewItemKind } from '../../../routes';
import { AddBelowProvider } from '../add/AddBelowProvider';
import { AddManyAction, AddManyButton } from '../add/AddManyButton';
import { PasteHost } from '../add/PasteHost';
import { BulkBar } from '../bulk/BulkBar';
import { BulkOutcomeHost } from '../bulk/BulkOutcomeHost';
import { KeysButton } from '../commands/KeysButton';
import { KeysDialog } from '../commands/KeysDialog';
import { ListKeysHost } from '../commands/ListKeysHost';
import { OpenCommandHost } from '../commands/OpenCommandHost';
import { BACKLOG_COLUMNS } from '../backlogApi';
import { BacklogFrame } from '../filter/BacklogFrame';
import type { BacklogFilterState } from '../filter/useBacklogFilter';
import { useReconnectSummary } from '../realtime/useReconnectSummary';
import { useTeammateChanges } from '../realtime/useTeammateChanges';
import { BacklogSearchBox } from '../search/BacklogSearchBox';
import { useBacklogSearch } from '../search/useBacklogSearch';
import { SelectionProvider } from '../selection/SelectionProvider';
import { useColumnSort } from '../sort/useColumnSort';
import { QueueFixedProvider } from '../strip/QueueFixedProvider';
import { BeforeYouPlan } from '../strip/BeforeYouPlan';
import { useCheckQueue } from '../strip/useCheckQueue';
import { useNewItemFromLink } from '../useNewItemFromLink';
import { SelectBar } from '../touch/SelectBar';
import { useTouchSelectMode } from '../touch/selectMode';
import { useSelectMoreActions } from '../touch/selectMoreActions';
import { NewItemRow } from './NewItemRow';
import { TouchRowList } from '../touch/TouchRowList';
import { useTouchReorder } from '../touch/useTouchReorder';
import { useSprintsEnabled } from '../../shell/useSprintsEnabled';
import { useTouchShell } from '../../../touch/useTouchShell';
import { ListDnd } from './ListDnd';
import { ListTable } from './ListTable';

const STORY_KINDS: readonly NewItemKind[] = NEW_ITEM_KINDS.filter(isStoryLevel);

// The list screen, inside the providers ListMode mounts: the selection around the shared frame (toolbar, filter, first-run state) around
// the ranked rows (drag to reorder) and the inline new-item row. The check queue narrows the rows first, then the
// search; either one on counts as a filter for what moving and adding mean.
export function ListScreen({ project, state }: { project: ProjectDto; state: BacklogFilterState }) {
  const touchReorder = useTouchReorder(project.id, state.queryKey);
  const { reorder } = touchReorder;
  const queue = useCheckQueue();
  const search = useBacklogSearch();
  // At 900px and below the rows are touch rows, not the table (SHIP-716 D1); no handles while filtering or selecting.
  const { touch } = useTouchShell();
  // At touch the queue lives in the Estimate sheet, so the list behind it keeps every row (SHIP-1626 BACKLOG-3).
  const queueNarrows = queue.active && !touch;
  const items = useMemo(() => state.rows.filter((row) => row.kind === 'item'), [state.rows]);
  const queued = useMemo(() => (touch ? items : queue.apply(items)), [touch, queue, items]);
  const searched = useMemo(() => search.apply(queued), [search, queued]);
  const sprintsOn = useSprintsEnabled();
  // Without sprints there is no Sprint column, so a list sorted by it is back in rank order.
  const shown = useMemo(
    () =>
      BACKLOG_COLUMNS.filter(
        (c) => (sprintsOn || c.id !== 'sprint') && !state.view.hidden.includes(c.id),
      ).map((c) => c.id),
    [sprintsOn, state.view.hidden],
  );
  const sort = useColumnSort(project.id, 'storiesBacklog', searched, shown);
  const rows = sort.rows;
  const unit = useEstimateUnit(project.id);
  const sortedColumn = BACKLOG_COLUMNS.find((c) => c.id === sort.sort?.column);
  const flashing = useTeammateChanges(project.id, items);
  // Drag stops for a filter, a search, a check queue or a column sort; adding stops for a filter or a search only
  // (a sort stops adding below a row, which ListTable handles).
  const addingOff = state.filtering || search.active;
  const narrowed = addingOff || queueNarrows;
  const filtering = narrowed || sort.sorted;
  const { selecting } = useTouchSelectMode();
  const selectActions = useSelectMoreActions(queue, state.backlog.data?.review ?? null);
  useReconnectSummary(state.queryKey);
  useNewItemFromLink(STORY_KINDS, (kind) => state.openAdd(kind));

  return (
    <QueueFixedProvider review={state.backlog.data?.review ?? null} queue={queue} queued={queued}>
      <SelectionProvider>
        <ListKeysHost />
        <OpenCommandHost rows={rows} projectKey={project.key} />
        <AddBelowProvider projectId={project.id} projectKey={project.key}>
          <PasteHost projectId={project.id} projectKey={project.key}>
            <AddManyAction>
              {(addMany) => (
                <BacklogFrame
                  project={project}
                  mode="list"
                  state={state}
                  reorder={reorder}
                  rowCount={rows.length}
                  shownRows={rows}
                  quietBanner={
                    touch && search.active && !state.filtering && !queueNarrows && !sort.sorted
                  }
                  filtering={filtering}
                  options={touch ? undefined : () => <AddManyButton />}
                  banner={
                    touch ? (
                      <BeforeYouPlan review={state.backlog.data?.review ?? null} queue={queue} />
                    ) : undefined
                  }
                  search={() => <BacklogSearchBox search={search} />}
                  keys={() => <KeysButton />}
                  moreActions={addMany ? [addMany, ...selectActions] : selectActions}
                  sort={
                    sort.sort
                      ? {
                          label: `${sortedColumn ? columnLabel(sortedColumn.id, sortedColumn.label, unit) : sort.sort.column}, ${sort.sort.direction === 'asc' ? 'ascending' : 'descending'}`,
                          onClear: sort.clear,
                        }
                      : undefined
                  }
                  movingOffText={
                    narrowed
                      ? "Moving is off while a filter is on. # still shows each item's place in the whole backlog."
                      : 'Moving is off while the list is sorted by a column. Click the sorted title until the arrow goes to get rank order back.'
                  }
                >
                  {(columns) => (
                    <>
                      {touch ? null : (
                        <div className="sticky top-0 z-[5] flex-none">
                          <BeforeYouPlan
                            review={state.backlog.data?.review ?? null}
                            queue={queue}
                          />
                        </div>
                      )}
                      <BulkOutcomeHost projectId={project.id} />
                      <SelectBar />
                      {touch ? (
                        <TouchRowList
                          rows={rows}
                          projectKey={project.key}
                          handles={!filtering && !selecting}
                          onHandleDrop={touchReorder.drop}
                          flashing={flashing}
                          filtered={addingOff}
                          searched={search.active ? search.query.trim() : ''}
                          addRow={
                            state.adding ? (
                              <NewItemRow
                                projectId={project.id}
                                projectKey={project.key}
                                columnCount={columns.length}
                                onClose={() => state.setAdding(false)}
                                initialType={state.addType}
                                request={state.addRequest}
                              />
                            ) : undefined
                          }
                        />
                      ) : (
                        <ListDnd
                          rows={rows}
                          filtering={filtering}
                          onReorder={(row, move) => void reorder.drop(row, move.beforeItemId)}
                        >
                          <ListTable
                            rows={rows}
                            columns={columns}
                            projectId={project.id}
                            projectKey={project.key}
                            adding={state.adding}
                            addType={state.addType}
                            addRequest={state.addRequest}
                            onCloseAdd={() => state.setAdding(false)}
                            dragDisabled={filtering}
                            flashing={flashing}
                            filtered={addingOff}
                            searched={search.active ? search.query.trim() : ''}
                            sort={sort.sort}
                            onSort={sort.onSort}
                          />
                        </ListDnd>
                      )}
                      <BulkBar
                        mode="list"
                        projectId={project.id}
                        projectKey={project.key}
                        view={state.backlog.data}
                      />
                      <KeysDialog />
                    </>
                  )}
                </BacklogFrame>
              )}
            </AddManyAction>
          </PasteHost>
        </AddBelowProvider>
      </SelectionProvider>
    </QueueFixedProvider>
  );
}
