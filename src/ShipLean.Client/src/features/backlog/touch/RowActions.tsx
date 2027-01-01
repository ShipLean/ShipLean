import { useContext, useState, type ReactNode } from 'react';
import { useQueryClient } from '@tanstack/react-query';
import type { SprintRef } from '@shiplean/core/api/refs';
import type { ParentRefDto } from '@shiplean/core/api/workItems';
import type { BacklogRowDto } from '@shiplean/core/api/views';
import { EstimateMark } from '../../../components/estimate/EstimateMark';
import { MoreButton } from '../../../touch/MoreButton';
import type { SheetAction } from '../../../touch/ActionSheet';
import { parentTypesOf } from '../../workItem/form/ParentField';
import { useSprintsEnabled } from '../../shell/useSprintsEnabled';
import { useItemPeek } from '../../itemPeek/useItemPeek';
import { moveToBacklogEdgePlan, moveToEdgePlan, moveToSprintPlan } from '../bulk/movePlan';
import { setParentPlan } from '../bulk/setPlans';
import { BulkRunContext, useBulkRunner } from '../bulk/useBulkRun';
import { activeBacklogView, cachedRow } from '../estimate/cachedRow';
import { useEstimate } from '../estimate/useEstimate';
import {
  estimateIcon,
  moveBottomIcon,
  moveTopIcon,
  openIcon,
  parentIcon,
  selectIcon,
  sprintIcon,
} from '../toolbar/moreIcons';
import { SelectionContext, useSelection } from '../selection/useSelection';
import { backlogTestIds as ids } from '../testIds';
import { PointsSheet } from './PointsSheet';
import { RowParentSheet } from './RowParentSheet';
import { RowSprintSheet } from './RowSprintSheet';
import { useTouchSelectMode } from './selectMode';

type Sub = 'points' | 'sprint' | 'parent';

// The mark with `own` as the number showing. The sum is the one last read; whether it is well over is worked out
// against that number, as PointsCell does.
function TokenMark({ row, own }: { row: BacklogRowDto; own: number | null }) {
  const { tokens } = row;
  if (tokens == null) return null;
  const sumOver = own !== null && tokens.childSum !== null && tokens.childSum > own * 1.25;
  return <EstimateMark tokens={{ ...tokens, own, sumOver }} type={row.type?.id ?? 'story'} />;
}

function Points({
  row,
  shown,
  onOpen,
}: {
  row: BacklogRowDto;
  shown: number | null;
  onOpen: (() => void) | null;
}) {
  const { tokens } = row;
  // In a token project the mark takes the points' place; `shown` is the own estimate, which may still be saving.
  if (tokens != null && (shown !== null || tokens.childSum !== null)) {
    const mark = <TokenMark row={row} own={shown} />;
    return onOpen === null ? (
      <span data-testid={ids.points}>{mark}</span>
    ) : (
      <button
        type="button"
        data-testid={ids.points}
        aria-label={`Estimate ${row.key}`}
        className="inline-grid min-h-[var(--touch-target)] min-w-[var(--touch-target)] place-items-center rounded-control active:bg-signal-soft"
        onClick={onOpen}
      >
        {mark}
      </button>
    );
  }
  if (shown !== null) {
    return (
      <span data-testid={ids.points} className="font-semibold tabular-nums">
        {shown}
      </span>
    );
  }
  if (onOpen === null) {
    return (
      <span data-testid={ids.points} title="Not estimated" className="font-semibold text-caution">
        ?
      </span>
    );
  }
  return (
    <button
      type="button"
      data-testid={ids.points}
      aria-label={`Estimate ${row.key}`}
      title="Not estimated"
      className="inline-grid min-h-[var(--touch-target)] min-w-[var(--touch-target)] place-items-center rounded-control font-semibold text-caution active:bg-signal-soft"
      onClick={onOpen}
    >
      ?
    </button>
  );
}

// The row's one-row writes, as today's bulk plans: the same K1 request and Undo toast as the bar and the drag.
function MoreActions({
  row,
  shown,
  open,
  setSub,
}: {
  row: BacklogRowDto;
  shown: number | null;
  open: () => void;
  setSub: (sub: Sub) => void;
}) {
  const runner = useBulkRunner();
  const queryClient = useQueryClient();
  const selectMode = useTouchSelectMode();
  const selection = useSelection();
  const selectable = useContext(SelectionContext) !== null;
  const sprintsOn = useSprintsEnabled();
  // Planning's top and bottom also take a row out of its sprint, as its bar does; the read holding the row says which.
  const planning = () => activeBacklogView(queryClient, row.id)?.mode === 'planning';
  const edge = (slot: 'first' | 'last') =>
    void runner.run(planning() ? moveToBacklogEdgePlan([row], slot) : moveToEdgePlan([row], slot));
  const actions: SheetAction[] = [
    { id: 'open', label: 'Open', icon: openIcon, onSelect: open },
    ...(selectable
      ? [
          {
            id: 'points',
            label: row.tokens != null ? 'Estimate' : 'Points',
            icon: estimateIcon,
            detail:
              row.tokens != null ? (
                <TokenMark row={row} own={shown} />
              ) : row.points === null ? (
                <span className="font-semibold text-caution">?</span>
              ) : (
                row.points
              ),
            onSelect: () => setSub('points'),
          } satisfies SheetAction,
        ]
      : []),
    ...(sprintsOn
      ? [
          {
            id: 'sprint',
            label: 'Sprint',
            icon: sprintIcon,
            detail: row.sprint?.name ?? 'Backlog',
            trailing: 'chevron',
            onSelect: () => setSub('sprint'),
          } satisfies SheetAction,
        ]
      : []),
    {
      id: 'parent',
      label: 'Parent',
      icon: parentIcon,
      detail: row.parent?.title ?? 'None',
      trailing: 'chevron',
      onSelect: () => setSub('parent'),
      disabled: row.type === null || parentTypesOf(row.type.id).length === 0,
    },
    {
      id: 'top',
      label: 'Move to top',
      icon: moveTopIcon,
      group: '',
      onSelect: () => edge('first'),
    },
    {
      id: 'bottom',
      label: 'Move to bottom',
      icon: moveBottomIcon,
      group: '',
      onSelect: () => edge('last'),
    },
    ...(selectable
      ? [
          {
            id: 'select',
            label: 'Select',
            icon: selectIcon,
            hint: 'Select this and others',
            onSelect: () => {
              selectMode.start();
              selection.toggle(row.id);
            },
          } satisfies SheetAction,
        ]
      : []),
  ];
  return <MoreButton actions={actions} label={`More for ${row.key}`} subtitle={row.title} />;
}

/**
 * The right edge of a touch row (SHIP-716 D9, Row ⋯): the points (a ? chip opening the Points sheet while there is no
 * estimate; in a token project the mark, which opens it too), then `children` (the assignee), then the ⋯ with Open,
 * Points, Sprint ›, Parent ›, Move to top, Move to bottom and Select. The ⋯ needs a BulkRunProvider (List, Planning,
 * Tree) and is off while selecting; Points and Select need the SelectionProvider, so Tree rows keep a display-only ?.
 */
export function RowActions({ row, children }: { row: BacklogRowDto; children?: ReactNode }) {
  const queryClient = useQueryClient();
  const peek = useItemPeek();
  const estimate = useEstimate(row);
  const { selecting } = useTouchSelectMode();
  const [sub, setSub] = useState<Sub | null>(null);
  const projectId = cachedRow(queryClient, row.id)?.projectId ?? null;
  const runner = useContext(BulkRunContext);
  const close = () => setSub(null);
  const pointsOpen = sub === 'points' || estimate.conflict !== null;
  return (
    <>
      <div className="flex flex-col items-center">
        <Points
          row={row}
          shown={estimate.shown}
          onOpen={estimate.editable && !selecting ? () => setSub('points') : null}
        />
        {children}
      </div>
      {runner !== null && !selecting && projectId !== null ? (
        <MoreActions
          row={row}
          shown={estimate.shown}
          open={() => peek.open(row.key)}
          setSub={setSub}
        />
      ) : null}
      {estimate.editable ? (
        <PointsSheet
          row={row}
          estimate={estimate}
          open={pointsOpen}
          onClose={() => {
            if (estimate.conflict !== null) estimate.keepTheirs();
            close();
          }}
        />
      ) : null}
      {sub === 'sprint' && projectId !== null && runner !== null ? (
        <RowSprintSheet
          row={row}
          projectId={projectId}
          onPick={(sprint: SprintRef | null) => void runner.run(moveToSprintPlan([row], sprint))}
          onClose={close}
        />
      ) : null}
      {sub === 'parent' && projectId !== null && runner !== null ? (
        <RowParentSheet
          row={row}
          projectId={projectId}
          onPick={(parent: ParentRefDto | null) =>
            void runner.run(
              setParentPlan([row], parent === null ? null : { id: parent.id, title: parent.title })
                .plan,
            )
          }
          onClose={close}
        />
      ) : null}
    </>
  );
}
