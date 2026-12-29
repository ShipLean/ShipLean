import { useMemo, useRef, useState, type KeyboardEvent, type PointerEvent } from 'react';
import { BULK_MAX_ROWS } from '@shiplean/core/api/backlogWrites';
import type { TokenTotalDto } from '@shiplean/core/api/estimates';
import type { SprintRef } from '@shiplean/core/api/refs';
import type { VelocityDto } from '@shiplean/core/api/sprints';
import type { BacklogRowDto, BacklogSectionDto } from '@shiplean/core/api/views';
import { moveToSprintPlan } from '../bulk/movePlan';
import { sprintSum, type SprintSum } from '../bulk/sprintSum';
import { useBulkRunner } from '../bulk/useBulkRun';
import { pullCut } from './pullCut';

/** Where the pull line sits in the Backlog section, and what Pull would do. */
export interface PullLine {
  /** The row the line is drawn under; null for no line, or for a line above the first row (`atTop`). */
  afterRowId: string | null;
  /** The cut is zero rows: the line is drawn above the first row. */
  atTop: boolean;
  /** The row falls above the line, so the Pull action would bring it into the sprint. */
  isPulled: (rowId: string) => boolean;
  /** The future sprints the line can fill, in order. Only real sprints: the forecast's hypothetical one has no id. */
  targets: readonly SprintRef[];
  target: SprintRef | null;
  chooseTarget: (sprintId: string) => void;
  /** How many rows Pull would take: the rows above the line, at most BULK_MAX_ROWS. */
  count: number;
  /** The rows above the line that have no estimate and count 0. */
  unestimated: number;
  /**
   * The sprint after the rows above the line join it, in the app's one format, with " · capped" and " · +n over". A
   * token project has no limit (`of` null): what the line takes is in `tokenTotal`, and the text follows it.
   */
  sum: Pick<SprintSum, 'after' | 'of' | 'over' | 'text'> | null;
  sumText: string;
  /** What the line takes in a token project, with the parts missing from the rows' own sums. Null in a points project. */
  tokenTotal: TokenTotalDto | null;
  /** The line has moved off what fits: Back to what fits shows. */
  moved: boolean;
  reset: () => void;
  pull: () => Promise<void>;
  /** The grip's handlers: dragging snaps below the row under the pointer; Alt+Up and Alt+Down move one row. */
  grip: {
    onPointerDown: (event: PointerEvent<HTMLElement>) => void;
    onKeyDown: (event: KeyboardEvent<HTMLElement>) => void;
  };
  /** The touch ▲ ▼: moves the line one item up (-1) or down (1). */
  moveBy: (delta: 1 | -1) => void;
  /** Whether the line has an item to move past in each direction. */
  canMove: { up: boolean; down: boolean };
  /** True once after a keyboard move, so the remounted grip takes focus back. */
  takeFocus: () => boolean;
}

export interface PullLineInput {
  section: BacklogSectionDto;
  /** The sprint sections: the line fills one of the future ones. */
  sprints: readonly BacklogSectionDto[];
  velocity: VelocityDto | null;
  forecast: boolean;
  projectId: string;
  /** A filter, search or check queue is on: the line is off while rows are hidden. */
  filtering: boolean;
}

const NOTHING: ReadonlySet<string> = new Set();

// A token project suggests no cut: the line starts at the top and stays where it is dragged.
const NO_CUT = { selected: 0, capped: false };

// What a row shows: its own estimate, else the sum of what is under it, else nothing.
const shownTokens = (row: BacklogRowDto) => row.tokens?.own ?? row.tokens?.childSum ?? null;

// What the line takes in a token project. Each row is a story or bug, so adding the rows counts nothing twice. A row
// that shows a sum brings the parts missing from it; a row with its own estimate is missing nothing. When no row taken
// shows anything, every one of them counts as missing, so the total is ? and not 0.
function tokensTaken(rows: readonly BacklogRowDto[]): TokenTotalDto {
  const total = rows.reduce((sum, row) => sum + (shownTokens(row) ?? 0), 0);
  const unestimated = rows.reduce((sum, row) => {
    const { own = null, childSum = null, unestimated: missing = 0 } = row.tokens ?? {};
    return sum + (own === null && childSum !== null ? missing : 0);
  }, 0);
  const nothing = rows.every((row) => shownTokens(row) === null);
  return { total, left: total, unestimated: nothing ? rows.length : unestimated };
}

const roomOf = (section: BacklogSectionDto, velocity: VelocityDto | null) =>
  sprintSum(section, [], velocity).of ?? 0;

function rowsBelow(y: number, rows: Element[]): number {
  let n = 0;
  for (const row of rows) {
    const box = row.getBoundingClientRect();
    if (y > box.top + box.height / 2) n++;
    else break;
  }
  return n;
}

/**
 * The forecast's cut as a line in the Backlog, which Pull moves above-the-line rows into the next sprint. In a token
 * project there is no forecast: the line is always there, for the user to drag.
 */
export function usePullLine({
  section,
  sprints,
  velocity,
  forecast,
  filtering,
}: PullLineInput): PullLine {
  const bulk = useBulkRunner();
  const [targetId, setTargetId] = useState<string | null>(null);
  const [cut, setCut] = useState<number | null>(null);
  const refocus = useRef(false);

  const rows = section.rows;
  const tokens = section.tokens != null;
  const futures = useMemo(
    () => sprints.filter((s) => s.sprint !== null && s.sprint.status === 'future'),
    [sprints],
  );
  const stack = useMemo(() => rows.map((row) => row.points), [rows]);
  const fits = (sprint: BacklogSectionDto) =>
    pullCut(stack, roomOf(sprint, velocity), sprint.points);
  const chosen = futures.find((s) => s.id === targetId);
  const fitting = tokens ? undefined : futures.find((s) => fits(s).selected > 0);
  const target = chosen ?? fitting ?? futures[0] ?? null;
  const auto = target === null ? null : tokens ? NO_CUT : fits(target);

  const on =
    (tokens || forecast) && !filtering && target !== null && auto !== null && rows.length > 0;
  const furthest = Math.min(rows.length, BULK_MAX_ROWS);
  const n = !on ? 0 : Math.min(cut ?? auto.selected, furthest);
  const taken: BacklogRowDto[] = rows.slice(0, n);
  const capped =
    on && ((n === BULK_MAX_ROWS && rows.length > BULK_MAX_ROWS) || (cut === null && auto.capped));
  const pulledIds = useMemo(
    () => (on ? new Set(rows.slice(0, n).map((r) => r.id)) : NOTHING),
    [on, rows, n],
  );
  const tokenTotal = on && tokens ? tokensTaken(taken) : null;
  const sum = !on
    ? null
    : tokenTotal !== null
      ? { after: tokenTotal.total, of: null, over: false, text: 'tokens' }
      : sprintSum(target, taken, velocity);
  const sumText =
    sum === null
      ? ''
      : [
          sum.text,
          capped ? `capped at ${BULK_MAX_ROWS} rows` : null,
          sum.over && sum.of !== null ? `+${sum.after - sum.of} over` : null,
        ]
          .filter((part) => part !== null)
          .join(' · ');

  // The line only counts as moved when it lands somewhere else than where it is shown.
  const move = (next: number) => {
    const to = Math.max(0, Math.min(furthest, next));
    setCut((current) => (to === Math.min(current ?? auto?.selected ?? 0, furthest) ? current : to));
  };
  const reset = () => setCut(null);

  function onPointerDown(event: PointerEvent<HTMLElement>) {
    if (!on) return;
    event.preventDefault();
    // The table's body, or at touch the block that holds the rows (data-pull-body).
    const body = event.currentTarget.closest('tbody, [data-pull-body]');
    if (body === null) return;
    document.body.classList.add('pulling');
    const track = (pointer: globalThis.PointerEvent) => {
      const shown = [
        ...body.querySelectorAll(
          `tr[data-section="${section.id}"][data-row-id], [data-pull-section="${section.id}"]`,
        ),
      ];
      move(rowsBelow(pointer.clientY, shown));
    };
    const release = () => {
      document.removeEventListener('pointermove', track);
      document.removeEventListener('pointerup', release);
      document.body.classList.remove('pulling');
    };
    document.addEventListener('pointermove', track);
    document.addEventListener('pointerup', release);
  }

  function onKeyDown(event: KeyboardEvent<HTMLElement>) {
    if (!on || !event.altKey || (event.key !== 'ArrowUp' && event.key !== 'ArrowDown')) return;
    event.preventDefault();
    event.stopPropagation();
    refocus.current = true;
    move(n + (event.key === 'ArrowDown' ? 1 : -1));
  }

  async function pull() {
    if (!on || taken.length === 0) return;
    const outcome = await bulk.run(moveToSprintPlan(taken, target.sprint));
    if (outcome.failed !== true) {
      setCut(null);
      setTargetId(null);
    }
  }

  return {
    afterRowId: on && n > 0 ? rows[n - 1].id : null,
    atTop: on && n === 0,
    isPulled: (rowId) => pulledIds.has(rowId),
    targets: futures.flatMap((s) => (s.sprint === null ? [] : [s.sprint])),
    target: on ? target.sprint : null,
    chooseTarget: (sprintId) => {
      setTargetId(sprintId);
      // Points go back to what fits the new sprint. Tokens have no such cut, so the drag stays.
      if (!tokens) setCut(null);
    },
    count: taken.length,
    unestimated: taken.filter((row) => (tokens ? shownTokens(row) : row.points) === null).length,
    sum,
    sumText,
    tokenTotal,
    // There is no "what fits" to go back to in a token project.
    moved: on && !tokens && cut !== null,
    reset,
    pull,
    grip: { onPointerDown, onKeyDown },
    moveBy: (delta) => {
      if (on) move(n + delta);
    },
    canMove: { up: on && n > 0, down: on && n < furthest },
    takeFocus: () => {
      const wanted = refocus.current;
      refocus.current = false;
      return wanted;
    },
  };
}
