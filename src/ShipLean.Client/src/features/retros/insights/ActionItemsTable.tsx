import { Fragment } from 'react';
import type { RetroActionRowDto } from '@shiplean/core/api/retros';
import { columnLabel } from '../../../components/estimate/columnLabel';
import { useEstimateUnit } from '../../../components/estimate/useEstimateUnit';
import { TypeIcon } from '../../../components/TypeIcon';
import { useTouchShell } from '../../../touch/useTouchShell';
import { useProjectSprints } from '../../workItem/workItemApi';
import { retrosTestIds as ids } from '../testIds';
import { AddActionItemButton } from './actions/AddActionItemButton';
import { ActionRow } from './actions/ActionRow';
import { nextSprintOf } from './actions/nextSprint';
import type { RetroInsightsSlotProps } from './InsightsSlotProps';
import { ActionItemCard } from './touch/ActionItemCard';
import { useSprintsEnabled } from '../../shell/useSprintsEnabled';

const HEAD = 'px-3 py-2 text-left text-[length:var(--text-xs)] font-semibold text-ink-muted';

const isOpen = (row: RetroActionRowDto) =>
  row.action.state.category !== 'completed' && row.action.state.category !== 'removed';

/** Open items first, then the rest, each group in the order it came. */
const openFirst = (rows: readonly RetroActionRowDto[]) => [
  ...rows.filter(isOpen),
  ...rows.filter((r) => !isOpen(r)),
];

/** Action items: every action item raised from a retro, with its sprint (or a button to pull it into the next one; neither while sprints are off) and its impact. */
export function ActionItemsTable({ project, insights }: RetroInsightsSlotProps) {
  const { touch } = useTouchShell();
  const sprints = useProjectSprints(project.id);
  const unit = useEstimateUnit(project.id);
  const sprintsOn = useSprintsEnabled();
  const next = sprints.data ? nextSprintOf(sprints.data) : undefined;
  const { actionItems } = insights;
  const done = actionItems.filter((r) => r.action.state.category === 'completed').length;
  const recurring = new Set(
    insights.themes.filter((t) => t.status === 'recurring').map((t) => t.theme.id),
  );
  return (
    <div className="flex flex-col gap-3">
      <p className="m-0 text-[length:var(--text-sm)] text-ink-muted">
        <TypeIcon type="action" /> <b>Action item</b> is a work item type at the same level as
        stories and bugs. It sits in the Stories backlog,{' '}
        {unit === 'tokens' ? 'carries an estimate' : 'carries points'} and{' '}
        {sprintsOn ? 'is pulled into a sprint' : 'moves on the Stories board'} like any story; it
        also links to the theme it addresses.
      </p>
      <section
        data-testid={ids.retroActionsSection}
        className="rounded-frame border border-edge bg-panel touch:rounded-none touch:border-0 touch:bg-transparent"
      >
        <header className="flex items-baseline gap-3 px-4 py-3 touch:px-0">
          <h2 className="m-0 text-[length:var(--text-md)] font-semibold touch:sr-only">
            Action items
          </h2>
          <span className="text-[length:var(--text-sm)] text-ink-muted">
            {actionItems.length - done} open · {done} done
          </span>
          <span className="flex-1" />
          <AddActionItemButton />
        </header>
        {actionItems.length === 0 ? (
          <p className="m-0 px-4 pb-4 text-[length:var(--text-sm)] text-ink-muted touch:px-0">
            Nothing here.
          </p>
        ) : touch ? (
          <div data-testid={ids.retroActionCards} className="grid gap-2 pb-3">
            {openFirst(actionItems).map((row, index, rows) => (
              <Fragment key={row.action.workItemId}>
                {!isOpen(row) && (index === 0 || isOpen(rows[index - 1])) ? (
                  <h3
                    data-testid={ids.retroActionDoneHeading}
                    className="m-0 pt-2 text-[length:var(--text-sm)] font-semibold text-ink-muted"
                  >
                    Done
                  </h3>
                ) : null}
                <ActionItemCard
                  projectId={project.id}
                  row={row}
                  next={next}
                  sprintsOn={sprintsOn}
                  mode={insights.mode}
                  recurring={row.theme ? recurring.has(row.theme.id) : false}
                />
              </Fragment>
            ))}
          </div>
        ) : (
          <div className="overflow-x-auto">
            <table data-testid={ids.retroActionsTable} className="w-full border-collapse">
              <thead>
                <tr>
                  <th className={HEAD}>Action</th>
                  <th className={HEAD}>Fix</th>
                  <th className={`${HEAD} text-right`}>Covers</th>
                  <th className={HEAD}>Theme</th>
                  <th className={HEAD}>Raised</th>
                  <th className={HEAD}>State</th>
                  {sprintsOn ? <th className={HEAD}>Sprint</th> : null}
                  <th className={`${HEAD} text-right`}>{columnLabel('points', 'Pts', unit)}</th>
                  <th className={HEAD}>Owner</th>
                  <th className={HEAD}>Impact</th>
                </tr>
              </thead>
              <tbody>
                {actionItems.map((row) => (
                  <ActionRow
                    key={row.action.workItemId}
                    projectId={project.id}
                    row={row}
                    next={next}
                    sprintsOn={sprintsOn}
                    mode={insights.mode}
                    recurring={row.theme ? recurring.has(row.theme.id) : false}
                  />
                ))}
              </tbody>
            </table>
          </div>
        )}
      </section>
    </div>
  );
}
