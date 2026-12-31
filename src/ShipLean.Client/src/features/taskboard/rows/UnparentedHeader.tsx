import { useEstimateUnit } from '../../../components/estimate/useEstimateUnit';
import { TypeIcon } from '../../../components/TypeIcon';
import { taskboardTestIds as ids } from '../testIds';
import { RowToggle } from './RowToggle';

/** The header of the row of tasks with no story or bug: Unparented, or Loose tasks on the No Feature board. */
export function UnparentedHeader({
  projectId,
  count,
  collapsed,
  onToggle,
  compact = false,
  loose = false,
}: {
  projectId: string;
  count: number;
  collapsed: boolean;
  onToggle: () => void;
  /** The phone lane's dashed header: ▼, title and "n tasks · no points" (or "not in total") on one line. */
  compact?: boolean;
  /** The No Feature board's row: no sprint there, so nothing about points. */
  loose?: boolean;
}) {
  const tasks = `${count} ${count === 1 ? 'task' : 'tasks'}`;
  const inTokens = useEstimateUnit(projectId) === 'tokens';
  const title = loose ? 'Loose tasks' : 'Unparented';
  const toggleLabel = loose ? 'loose tasks' : 'unparented tasks';
  if (compact) {
    return (
      <div
        data-testid={ids.rowHeader}
        className="flex min-h-10 items-center gap-2 relative z-[1] rounded-md border border-dashed border-edge bg-panel py-0 pl-0.5 pr-1"
      >
        <RowToggle collapsed={collapsed} onToggle={onToggle} label={toggleLabel} />
        <b data-testid={ids.rowTitle} className="min-w-0 flex-1 truncate font-semibold">
          {title}
        </b>
        <span
          data-testid={ids.rowCount}
          className="whitespace-nowrap pr-1.5 text-[length:var(--text-xs)] text-ink-muted"
        >
          {loose ? tasks : `${tasks} · ${inTokens ? 'not in total' : 'no points'}`}
        </span>
      </div>
    );
  }
  return (
    // A loose row can be very tall: without content-start the grid spreads these lines down it.
    <div
      data-testid={ids.rowHeader}
      className={`grid gap-1 px-2 py-2 ${loose ? 'content-start' : ''}`}
    >
      <div className="flex items-center gap-2 text-[length:var(--text-xs)] text-ink-muted">
        <RowToggle collapsed={collapsed} onToggle={onToggle} label={toggleLabel} />
        <TypeIcon type="task" />
        <span className="flex-1" />
        <span data-testid={ids.rowCount}>{tasks}</span>
      </div>
      <span data-testid={ids.rowTitle} className="text-[length:var(--text-sm)] text-ink">
        {title}
      </span>
      {collapsed ? null : (
        <span className="text-[length:var(--text-xs)] text-ink-muted">
          Tasks with no story or bug.
          {loose
            ? ''
            : inTokens
              ? " They are not in the sprint's total."
              : ' They carry no sprint points.'}
        </span>
      )}
    </div>
  );
}
