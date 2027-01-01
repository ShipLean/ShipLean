import type { BacklogRowDto } from '@shiplean/core/api/views';
import { SplitBar } from '../../../components/SplitBar';
import { useSprintsEnabled } from '../../shell/useSprintsEnabled';
import { backlogTestIds as ids } from '../testIds';
import { countStoryLevelUnder } from './countUnder';

const share = (count: number, total: number) => `${(count / total) * 100}%`;

// Progress over the story-level items under the row, nested Features' included: a bar and "n / m done".
export function LevelProgress({ row }: { row: BacklogRowDto }) {
  const sprintsOn = useSprintsEnabled();
  const counts = countStoryLevelUnder(row);
  return (
    <div
      data-testid={ids.levelProgress}
      className="flex min-w-0 flex-1 items-center gap-[var(--space-2)]"
    >
      {sprintsOn ? <SprintBands {...counts} /> : <StartedBands {...counts} />}
      <span
        data-testid={ids.levelProgressText}
        className="text-[length:var(--text-xs)] text-ink-muted"
      >
        {counts.closed} / {counts.total} done
      </span>
    </div>
  );
}

type Counts = ReturnType<typeof countStoryLevelUnder>;

const barClass = 'flex max-w-[140px] min-w-0 flex-1';

// Bands for done, open in the current sprint and open in another sprint, then the bare track for open work in no sprint.
function SprintBands({ closed, total, current, other }: Counts) {
  const notPlanned = total - closed - current - other;
  return (
    <span
      data-testid={ids.levelProgressBar}
      className={`${barClass} h-1.5 overflow-hidden rounded-full bg-sunken`}
      title={`${closed} done · ${current} in current sprint · ${other} in another sprint · ${notPlanned} not in a sprint`}
    >
      <i
        data-testid={ids.levelProgressDone}
        className="block h-full"
        style={{
          width: total === 0 ? '0%' : share(closed, total),
          background: 'var(--state-completed)',
        }}
      />
      {current > 0 && (
        <i
          data-testid={ids.levelProgressCurrent}
          className="block h-full"
          style={{ width: share(current, total), background: 'var(--progress-current-sprint)' }}
        />
      )}
      {other > 0 && (
        <i
          data-testid={ids.levelProgressOther}
          className="block h-full"
          style={{ width: share(other, total), background: 'var(--progress-other-sprint)' }}
        />
      )}
    </span>
  );
}

// Without sprints: done, in progress, then the bare track for work not started, as on the Task boards list.
function StartedBands({ closed, total, inProgress }: Counts) {
  return (
    <span
      data-testid={ids.levelProgressBar}
      className={barClass}
      title={`${closed} done · ${inProgress} in progress · ${total - closed - inProgress} not started`}
    >
      <SplitBar done={closed} inProgress={inProgress} total={total} unit="stories and bugs" />
    </span>
  );
}
