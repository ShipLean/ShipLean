import type { RetroActionRowDto, RetroInsightsMode } from '@shiplean/core/api/retros';
import type { SprintDto } from '@shiplean/core/api/sprints';
import { Avatar } from '../../../../components/Avatar';
import { Chip } from '../../../../components/Chip';
import { EstimateMark } from '../../../../components/estimate/EstimateMark';
import { StateDot } from '../../../../components/StateDot';
import { TypeIcon } from '../../../../components/TypeIcon';
import { ItemLink } from '../../../itemPeek/ItemLink';
import { retroFixOptions } from '../../../retroShared/actionDialog/retroFixTypes';
import { retrosTestIds as ids } from '../../testIds';
import { PullButton } from '../actions/PullButton';
import { VerdictChip } from '../recurring/VerdictChip';

/** The fix type's label, or undefined when the action has none. */
const fixLabel = (row: RetroActionRowDto) =>
  row.action.fixType ? retroFixOptions.find((o) => o.id === row.action.fixType)?.label : undefined;

/**
 * One action item on a phone: key, state and points; title (the whole card opens the item through the title's link);
 * theme; fix, covers and raised; then the pull button on its own row when there is no sprint; then the sprint, the owner
 * and, right-aligned, the impact.
 */
export function ActionItemCard({
  projectId,
  row,
  next,
  sprintsOn,
  recurring,
  mode,
}: {
  projectId: string;
  row: RetroActionRowDto;
  next: SprintDto | undefined;
  sprintsOn: boolean;
  recurring: boolean;
  mode: RetroInsightsMode;
}) {
  const { action, owner, theme } = row;
  const open = action.state.category !== 'completed' && action.state.category !== 'removed';
  const details = [
    fixLabel(row) ? `Fix: ${fixLabel(row)}` : null,
    `Covers ${action.pointCount}`,
    row.raisedIn ? `Raised ${row.raisedIn.name}` : null,
  ].filter((part) => part !== null);
  return (
    <article
      data-testid={ids.retroActionCard}
      data-item-key={action.key}
      className="relative grid gap-1 rounded-panel border border-edge bg-panel px-3 py-2 text-[length:var(--text-sm)]"
    >
      {/* A long state beside a wide sum doesn't fit 320 px: the estimate drops to a line of its own. */}
      <div className={`flex items-center gap-2${row.tokens != null ? ' flex-wrap' : ''}`}>
        <TypeIcon type="action" />
        <span className="font-mono text-[length:var(--text-xs)] text-ink-muted">{action.key}</span>
        <StateDot category={action.state.category} name={action.state.name} />
        <span className="flex-1" />
        <span className="text-[length:var(--text-xs)] text-ink-muted tabular-nums">
          {row.tokens != null ? (
            <EstimateMark tokens={row.tokens} type="action" />
          ) : action.points === null ? (
            '— pts'
          ) : (
            `${action.points} pts`
          )}
        </span>
      </div>
      <ItemLink
        itemKey={action.key}
        testId={ids.retroActionCardLink}
        className="flex min-h-[var(--touch-target)] items-center font-semibold text-ink no-underline after:absolute after:inset-0 after:content-['']"
      >
        {action.title}
      </ItemLink>
      {theme ? (
        <div className="flex items-center gap-1.5">
          <span className="text-ink-muted">#</span>
          {theme.name}
          {recurring ? (
            <span data-recurring="">
              <Chip tone="warn">↻ Recurring</Chip>
            </span>
          ) : null}
        </div>
      ) : null}
      <div className="text-[length:var(--text-xs)] text-ink-muted">{details.join(' · ')}</div>
      {sprintsOn && !action.sprint && open && next ? (
        <div className="flex min-h-[var(--touch-target)] items-center">
          <PullButton projectId={projectId} itemKey={action.key} sprint={next} touch />
        </div>
      ) : null}
      <div className="flex min-h-[var(--touch-target)] items-center gap-x-3">
        {sprintsOn && action.sprint ? (
          <span data-testid={ids.retroActionCardSprint} data-cell="sprint">
            {action.sprint.name}
          </span>
        ) : null}
        {owner ? (
          <span data-cell="owner" className="inline-flex items-center gap-1.5">
            <Avatar {...owner} />
            {owner.name}
          </span>
        ) : open ? (
          <span
            data-testid={ids.retroActionUnassigned}
            data-cell="owner"
            className="inline-flex items-center gap-1.5 text-ink-muted"
          >
            <span
              aria-hidden="true"
              className="inline-block size-[var(--text-lg)] rounded-full border border-dashed border-edge"
            />
            Unassigned
          </span>
        ) : null}
        <span data-cell="impact" className="relative ml-auto">
          {row.impact ? (
            <VerdictChip verdict={row.impact} mode={mode} />
          ) : open ? (
            <span
              data-testid={ids.retroActionImpactPending}
              className="text-[length:var(--text-xs)] text-ink-muted italic"
            >
              impact when done
            </span>
          ) : null}
        </span>
      </div>
    </article>
  );
}
