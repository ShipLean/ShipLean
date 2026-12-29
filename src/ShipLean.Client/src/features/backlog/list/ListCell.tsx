import type { StateLockDto } from '@shiplean/core/api/workItems';
import { StateLockIcon } from '../../../components/stateLock/StateLockIcon';
import { stateLockChipText } from '../../../components/stateLock/stateLockText';
import { Avatar } from '../../../components/Avatar';
import { StateDot } from '../../../components/StateDot';
import type { BacklogRowDto } from '@shiplean/core/api/views';
import { PointsCell } from '../estimate/PointsCell';
import { TitleCell } from '../selection/TitleCell';
import type { BacklogColumnId } from '../backlogApi';
import { backlogTestIds as ids } from '../testIds';
import { ParentCell } from './ParentCell';
import { SprintCell } from './SprintCell';
import { TagsCell } from './TagsCell';

// One cell of a list row.
export function ListCell({
  row,
  column,
  projectKey,
}: {
  row: BacklogRowDto;
  column: BacklogColumnId;
  projectKey: string;
}) {
  switch (column) {
    case 'rank':
      return <span data-testid={ids.rank}>{row.rank}</span>;
    case 'key':
      return <span data-testid={ids.key}>{row.key}</span>;
    case 'title':
      return <TitleCell row={row} projectKey={projectKey} />;
    case 'parent':
      return <ParentCell parent={row.parent} />;
    case 'state':
      return row.state ? <StateCell state={row.state} lock={row.stateLock} /> : null;
    case 'points':
      return <PointsCell row={row} />;
    case 'sprint':
      return <SprintCell sprint={row.sprint} />;
    case 'assignee':
      return (
        <span data-testid={ids.assignee}>
          <Avatar {...(row.assignee ?? {})} />
        </span>
      );
    case 'tags':
      return <TagsCell tags={row.tags} />;
  }
}

/**
 * The padlock and the ring of a locked row. Rows are dense: the chip's words are its name and its tooltip. A table's
 * State column draws the two closer together.
 */
export function RowLock({ lock, dense = false }: { lock: StateLockDto; dense?: boolean }) {
  const words = stateLockChipText(lock);
  return (
    <span
      data-testid={ids.rowLock}
      role="img"
      aria-label={words}
      title={words}
      className={`inline-flex flex-none items-center ${dense ? 'gap-1' : 'gap-2'}`}
    >
      <StateLockIcon lock={lock} />
      <span className="state-lock-ring" data-phase={lock.phase} />
    </span>
  );
}

/**
 * The state of a table row. The column is never narrower than "Ready for test" beside the lock and ring, locked or not.
 * A lock must not widen it: the line with the marks takes no part in sizing it (contain), an unseen copy of the name
 * before it does, and a longer name with no room left beside the marks is cut.
 */
export function StateCell({
  state,
  lock,
}: {
  state: NonNullable<BacklogRowDto['state']>;
  lock: StateLockDto | null | undefined;
}) {
  const dot = <StateDot category={state.category} name={state.name} />;
  // 121px: the dot, "Ready for test", the lock, the ring and the 4px gaps between them.
  const column = 'block min-w-[121px]';
  if (!lock) {
    return (
      <span data-testid={ids.state} className={column}>
        {dot}
      </span>
    );
  }
  return (
    <span
      data-name={state.name}
      // The 13px are the dot and its gap.
      className={`${column} before:invisible before:block before:h-0 before:overflow-hidden before:pl-[13px] before:whitespace-nowrap before:content-[attr(data-name)]`}
    >
      <span className="flex items-center gap-1 [contain:inline-size]">
        <span
          data-testid={ids.state}
          title={state.name}
          className="min-w-0 [&>span]:block [&>span]:truncate [&>span>span]:mr-1.5 [&>span>span]:inline-block [&>span>span]:align-middle"
        >
          {dot}
        </span>
        <RowLock lock={lock} dense />
      </span>
    </span>
  );
}
