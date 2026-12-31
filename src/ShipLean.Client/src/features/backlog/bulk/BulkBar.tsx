import { useMemo, useState } from 'react';
import { showToast } from '../../../components/toastStore';
import type { WorkItemTypeId } from '@shiplean/core/api/refs';
import { BULK_MAX_ROWS } from '@shiplean/core/api/backlogWrites';
import type { BacklogRowDto, BacklogViewDto } from '@shiplean/core/api/views';
import { useProjectSprints, useProjectStates } from '../../workItem/workItemApi';
import { parentTypesOf } from '../../workItem/form/ParentField';
import { useSprintsEnabled } from '../../shell/useSprintsEnabled';
import { useEstimateUnit } from '../../../components/estimate/useEstimateUnit';
import { useTouchShell } from '../../../touch/useTouchShell';
import { useListCommand } from '../commands/listCommands';
import { CANCEL } from '../commands/useListKeys';
import { useSelection } from '../selection/useSelection';
import { backlogTestIds as ids } from '../testIds';
import { BulkMenu } from './BulkMenus';
import type { MoveTarget } from './BulkSprintSheet';
import { TouchBulkBar } from './TouchBulkBar';
import { ParentMenuBody } from './ParentMenuBody';
import { PointsMenuBody } from './PointsMenuBody';
import { SprintMoveButton } from './SprintMoveButton';
import { StateMenuBody } from './StateMenuBody';
import { TagMenuBody } from './TagMenuBody';
import { moveToBacklogEdgePlan, moveToEdgePlan, moveToSprintPlan } from './movePlan';
import {
  isUnestimated,
  removePlan,
  setEstimatePlan,
  setParentPlan,
  setPointsPlan,
  setStatePlan,
  setTagPlan,
  stateNamesFor,
  type SetPlan,
} from './setPlans';
import { runClearingSelection } from './runClearingSelection';
import { sprintSum } from './sprintSum';
import { useBulkRunner, type BulkPlan } from './useBulkRun';

/** The backlog as the screen read it (`undefined` while it has not been), and the project, for the bar's actions. */
export interface BulkBarProps {
  mode: 'list' | 'planning';
  projectId: string;
  projectKey: string;
  view: BacklogViewDto | undefined;
}

const rankOf = (row: BacklogRowDto) => row.rank ?? Number.MAX_SAFE_INTEGER;

function allRows(view: BacklogViewDto | undefined): BacklogRowDto[] {
  if (view === undefined) return [];
  return [...view.rows, ...view.sections.flatMap((section) => section.rows)].sort(
    (a, b) => rankOf(a) - rankOf(b),
  );
}

const sumPoints = (rows: readonly BacklogRowDto[]) =>
  rows.reduce((sum, row) => sum + (row.points ?? 0), 0);

// The action bar over a selection: move, set, remove. Nothing here assigns: work is pulled.
export function BulkBar({ mode, projectId, view }: BulkBarProps) {
  const selection = useSelection();
  const runner = useBulkRunner();
  const states = useProjectStates(projectId).data ?? [];
  const sprints = useProjectSprints(projectId).data ?? [];
  const [moving, setMoving] = useState(false);
  const { touch } = useTouchShell();
  const unit = useEstimateUnit(projectId);
  const sprintsOn = useSprintsEnabled();

  const rows = useMemo(() => allRows(view), [view]);
  const selected = selection.selectedRows(rows);
  const count = selection.count;
  const tooMany = count > BULK_MAX_ROWS;

  // Planning moves into its own sections; the list has none, so a sprint holds what the shown rows put in it.
  // Without sprints there is nowhere to move to but the top or the bottom.
  const targets: MoveTarget[] = !sprintsOn
    ? []
    : mode === 'planning'
      ? (view?.sections ?? []).flatMap((section) =>
          section.sprint === null || section.sprint.status === 'past'
            ? []
            : [{ sprint: section.sprint, section }],
        )
      : sprints
          .filter((sprint) => sprint.status !== 'past')
          .map((sprint) => ({
            sprint: { id: sprint.id, name: sprint.name, status: sprint.status },
            section: {
              id: sprint.id,
              title: sprint.name,
              sprint,
              points: sumPoints(rows.filter((row) => row.sprint?.id === sprint.id)),
              capacity: null,
              rows: [],
            },
          }));

  async function apply(set: SetPlan | { plan: BulkPlan; skipped: null }, clearFirst = false) {
    setMoving(false);
    if (set.plan.items.length === 0) {
      showToast(set.skipped ?? 'Nothing to change', { tone: 'warn' });
      return;
    }
    if (clearFirst) await runClearingSelection(selection, runner, set.plan);
    else await runner.run(set.plan);
  }

  const moveTo = (target: MoveTarget) =>
    apply({ plan: moveToSprintPlan(selected, target.sprint), skipped: null }, true);
  const moveToEdge = (slot: 'first' | 'last') =>
    apply(
      {
        plan:
          mode === 'planning'
            ? moveToBacklogEdgePlan(selected, slot)
            : moveToEdgePlan(selected, slot),
        skipped: null,
      },
      true,
    );

  useListCommand('moveMenu', (arg) => {
    // The chord ended without a pick (Esc, or a key that is no move): the hints go, selection or not.
    if (arg === CANCEL) {
      setMoving(false);
      return;
    }
    if (count === 0 || tooMany) return;
    if (arg === undefined) {
      setMoving(true);
      return;
    }
    const key = String(arg).toLowerCase();
    if (key === 't') void moveToEdge('first');
    else if (key === 'b') void moveToEdge('last');
    else if (targets[Number(key) - 1] !== undefined) void moveTo(targets[Number(key) - 1]);
    else setMoving(false);
  });

  const unestimated = selected.filter(isUnestimated).length;
  const setEstimate = (value: number | null) =>
    void apply((unit === 'tokens' ? setEstimatePlan : setPointsPlan)(selected, value));
  // Only parents every selected type may have.
  const parentTypes = selected.reduce<WorkItemTypeId[] | null>((common, row) => {
    const types = row.type === null ? [] : parentTypesOf(row.type.id);
    return common === null ? types : common.filter((type) => types.includes(type));
  }, null);

  return (
    <>
      <span role="status" aria-live="polite" className="sr-only">
        {count === 0 ? '' : `${count} selected`}
      </span>
      {count > 0 && touch ? (
        <TouchBulkBar
          count={count}
          selected={selected}
          projectId={projectId}
          targets={targets}
          velocity={view?.velocity ?? null}
          states={states}
          stateNames={stateNamesFor(selected, states)}
          parentTypes={parentTypes ?? []}
          onMoveTo={(target) => void moveTo(target)}
          onMoveToBacklog={() =>
            void apply({ plan: moveToSprintPlan(selected, null), skipped: null }, true)
          }
          onMoveToEdge={(slot) => void moveToEdge(slot)}
          unit={unit}
          onSetPoints={setEstimate}
          onSetState={(name) => void apply(setStatePlan(selected, states, name))}
          onSetParent={(parent) => void apply(setParentPlan(selected, parent))}
          onAddTag={(tag) => void apply(setTagPlan(selected, tag))}
        />
      ) : null}
      {count === 0 || touch ? null : (
        <div
          data-testid={ids.bulkBar}
          role="toolbar"
          aria-label="Actions for the selected rows"
          className="sticky bottom-0 z-[5] flex flex-none flex-wrap items-center gap-2 border-t-2 border-signal bg-panel px-4 py-2 shadow-[0_-6px_18px_rgb(0_0_0/0.08)]"
        >
          <div className="grid leading-tight whitespace-nowrap">
            <b data-testid={ids.bulkCount} className="text-[length:var(--text-md)]">
              {count} selected
            </b>
            <span className="text-[length:var(--text-xs)] text-ink-muted">
              {/* Tokens are not added up here: a selected row's sum may already hold another's. */}
              {unit === 'tokens' ? null : `${sumPoints(selected)} pts`}
              {unestimated > 0 ? (
                <>
                  {unit === 'tokens' ? null : ' · '}
                  <span className="font-semibold text-caution">{unestimated} not estimated</span>
                </>
              ) : null}
            </span>
          </div>
          <button
            type="button"
            data-testid={ids.bulkClear}
            className="btn-ghost"
            title="Clear the selection"
            onClick={selection.clear}
          >
            Clear <kbd className="ml-1 font-mono text-[length:var(--text-2xs)]">Esc</kbd>
          </button>
          {tooMany ? (
            <span
              data-testid={ids.bulkLimit}
              className="text-[length:var(--text-sm)] font-semibold text-caution"
            >
              Select {BULK_MAX_ROWS} rows or fewer to act on them.
            </span>
          ) : null}
          <span aria-hidden="true" className="w-px self-stretch bg-edge" />
          <div className="flex flex-wrap items-center gap-1.5">
            <span className="text-[length:var(--text-2xs)] font-semibold tracking-wide text-ink-muted uppercase">
              Move to
            </span>
            {targets.map((target, n) => (
              <SprintMoveButton
                key={target.sprint.id}
                name={target.sprint.name}
                current={target.sprint.status === 'current'}
                sum={sprintSum(target.section, selected, view?.velocity ?? null)}
                hint={moving ? n + 1 : undefined}
                disabled={tooMany}
                onMove={() => void moveTo(target)}
              />
            ))}
            <button
              type="button"
              data-testid={ids.bulkMoveTop}
              disabled={tooMany}
              className="btn-ghost disabled:opacity-50"
              onClick={() => void moveToEdge('first')}
            >
              {moving ? <kbd className="mr-1 font-mono">T</kbd> : null}Top
            </button>
            <button
              type="button"
              data-testid={ids.bulkMoveBottom}
              disabled={tooMany}
              className="btn-ghost disabled:opacity-50"
              onClick={() => void moveToEdge('last')}
            >
              {moving ? <kbd className="mr-1 font-mono">B</kbd> : null}Bottom
            </button>
          </div>
          <span aria-hidden="true" className="w-px self-stretch bg-edge" />
          <div className="flex flex-wrap items-center gap-1.5">
            <span className="text-[length:var(--text-2xs)] font-semibold tracking-wide text-ink-muted uppercase">
              Set
            </span>
            <BulkMenu
              testId={ids.bulkSetPoints}
              label={unit === 'tokens' ? 'Estimate' : 'Points'}
              disabled={tooMany}
            >
              {(close) => (
                <PointsMenuBody
                  unit={unit}
                  onSet={(value) => {
                    close();
                    setEstimate(value);
                  }}
                />
              )}
            </BulkMenu>
            <BulkMenu testId={ids.bulkSetState} label="State" disabled={tooMany}>
              {(close) => (
                <StateMenuBody
                  names={stateNamesFor(selected, states)}
                  states={states}
                  onPick={(name) => {
                    close();
                    void apply(setStatePlan(selected, states, name));
                  }}
                />
              )}
            </BulkMenu>
            <BulkMenu testId={ids.bulkSetParent} label="Parent" disabled={tooMany}>
              {(close) => (
                <ParentMenuBody
                  projectId={projectId}
                  types={parentTypes ?? []}
                  onPick={(parent) => {
                    close();
                    void apply(setParentPlan(selected, parent));
                  }}
                />
              )}
            </BulkMenu>
            <BulkMenu testId={ids.bulkSetTag} label="Tag" disabled={tooMany}>
              {(close) => (
                <TagMenuBody
                  onAdd={(tag) => {
                    close();
                    void apply(setTagPlan(selected, tag));
                  }}
                />
              )}
            </BulkMenu>
            <button
              type="button"
              data-testid={ids.bulkRemove}
              disabled={tooMany}
              className="btn-ghost disabled:opacity-50"
              onClick={() => void apply(removePlan(selected, states), true)}
            >
              Remove
            </button>
          </div>
        </div>
      )}
    </>
  );
}
