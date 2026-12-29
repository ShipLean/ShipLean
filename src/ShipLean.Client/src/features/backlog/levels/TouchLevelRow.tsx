import type { MouseEvent } from 'react';
import type { BacklogRowDto } from '@shiplean/core/api/views';
import { stateLockChipText } from '../../../components/stateLock/stateLockText';
import { StateDot } from '../../../components/StateDot';
import { TypeIcon } from '../../../components/TypeIcon';
import { useItemPeek } from '../../itemPeek/useItemPeek';
import { RowLock } from '../list/ListCell';
import { ParentCell } from '../list/ParentCell';
import { backlogTestIds as ids } from '../testIds';
import { countUnder } from './countUnder';
import type { LevelBacklogLevel } from './levelColumns';
import { LevelPoints } from './LevelPoints';
import { LevelProgress } from './LevelProgress';
import { LevelRowMore } from './LevelRowMore';

// Taps on these keep their own behaviour instead of opening the row.
const inside = 'a, button, input, select, textarea, label';

/**
 * One Feature or Epic as a touch row (900px and below, SHIP-716 D1 and D8): the title, a meta line (key, state, parent or
 * Features count), and a progress line (the bar, "n / m done", own points with the sum under it). No handle, as on desktop
 * these rows don't drag. Tapping the row opens the item modal.
 */
export function TouchLevelRow({
  row,
  projectKey,
  level,
}: {
  row: BacklogRowDto;
  projectKey: string;
  level: LevelBacklogLevel;
}) {
  const peek = useItemPeek();
  const featureCount = countUnder(row, 'feature').total;
  const closed = row.state?.category === 'completed';
  const tap = (event: MouseEvent<HTMLDivElement>) => {
    // The ⋯ sheet is a portal inside this row: React bubbles its taps here, so only taps on the row's own DOM open it.
    if (!event.currentTarget.contains(event.target as Node)) return;
    if (event.target instanceof Element && event.target.closest(inside) !== null) return;
    peek.open(row.key);
  };
  return (
    <div
      role="button"
      tabIndex={0}
      // The row is a button, so nothing inside it is read out: its name has to say who holds the state.
      aria-label={`${row.key} ${row.title}${row.stateLock ? `, ${stateLockChipText(row.stateLock)}` : ''}`}
      data-testid={ids.row}
      data-project-key={projectKey}
      data-key={row.key}
      onClick={tap}
      onKeyDown={(event) => {
        if (event.key === 'Enter' && event.target === event.currentTarget) peek.open(row.key);
      }}
      className={`flex min-h-[var(--touch-target)] items-stretch border-b border-edge text-[length:var(--text-sm)] ${closed ? 'text-ink-muted' : 'text-ink'}`}
    >
      <div className="flex w-9 flex-none items-start justify-center pt-2.5 text-[length:var(--text-xs)] text-ink-muted tabular-nums">
        <span data-testid={ids.rank}>{row.rank}</span>
      </div>
      <div className="min-w-0 flex-1 py-2">
        <div className="flex items-start gap-1.5">
          {row.type ? (
            <span className="mt-0.5 flex-none">
              <TypeIcon type={row.type.id} />
            </span>
          ) : null}
          <span data-testid={ids.title} className="line-clamp-2 min-w-0 font-medium break-words">
            {row.title}
          </span>
        </div>
        <div
          data-testid={ids.levelTouchMeta}
          className="mt-1 flex flex-wrap items-center gap-x-2 gap-y-1 text-[length:var(--text-xs)] text-ink-muted"
        >
          <span data-testid={ids.key}>{row.key}</span>
          {row.state ? (
            <span className="inline-flex items-center gap-2">
              <span data-testid={ids.state}>
                <StateDot category={row.state.category} name={row.state.name} />
              </span>
              {row.stateLock ? <RowLock lock={row.stateLock} /> : null}
            </span>
          ) : null}
          {level === 'epics' ? (
            <span data-testid={ids.levelFeatureCount}>
              {featureCount} {featureCount === 1 ? 'Feature' : 'Features'}
            </span>
          ) : null}
          {row.parent ? (
            <span className="max-w-full min-w-0 break-words">
              <ParentCell parent={row.parent} />
            </span>
          ) : null}
          {row.parent?.type.id === 'feature' ? (
            <span data-testid={ids.levelNested}>(nested)</span>
          ) : null}
        </div>
        <div
          data-testid={ids.levelTouchProgress}
          className="mt-1 flex items-center gap-2 text-[length:var(--text-xs)]"
        >
          <div className="min-w-0 flex-1">
            <LevelProgress row={row} />
          </div>
          <LevelPoints row={row} />
        </div>
      </div>
      <div className="flex flex-none items-center">
        <LevelRowMore row={row} />
      </div>
    </div>
  );
}
