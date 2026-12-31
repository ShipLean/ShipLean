import type { NoFeatureSummaryDto } from '@shiplean/core/api/views';
import { formatTokens } from '@shiplean/core/tokens';
import { EstimateTotal, nothingEstimated } from '../../components/estimate/EstimateTotal';
import { noFeatureBoardTestIds as ids } from './testIds';

/** The roll-up of the work with no Feature. A project with no points to show (a token project, or nothing pointed) gets a bar of its stories and bugs. */
export function NoFeatureBoardHeader({ summary }: { summary: NoFeatureSummaryDto }) {
  const { tokens, storiesClosed, storiesInProgress, storiesTotal, looseTasks } = summary;
  const share = (count: number) =>
    storiesTotal === 0 ? 0 : Math.round((count / storiesTotal) * 100);
  const hasPoints = tokens == null && summary.pointsTotal !== null;
  return (
    <section
      data-testid={ids.header}
      aria-label="No Feature"
      className="grid gap-1.5 border-b border-edge bg-panel px-4 pt-2 pb-3"
    >
      <h1 data-testid={ids.title} className="m-0 text-[length:var(--text-lg)] font-semibold">
        No Feature
      </h1>
      <div className="flex flex-wrap items-center gap-x-4 gap-y-1.5 text-[length:var(--text-sm)] text-ink-muted">
        <span data-testid={ids.stories}>
          <b className="text-ink">{storiesClosed}</b> of <b className="text-ink">{storiesTotal}</b>{' '}
          stories and bugs closed
        </span>
        {hasPoints ? (
          <span data-testid={ids.points} className="whitespace-nowrap">
            <b className="text-ink">{summary.pointsDone ?? 0}</b>/
            <b className="text-ink">{summary.pointsTotal}</b> pts
          </span>
        ) : (
          <span
            data-testid={ids.bar}
            data-done={share(storiesClosed)}
            data-in-progress={share(storiesInProgress)}
            role="img"
            aria-label={`${storiesClosed} done, ${storiesInProgress} in progress, ${storiesTotal - storiesClosed - storiesInProgress} not started`}
            className="inline-flex h-1.5 w-40 overflow-hidden rounded-[3px] bg-sunken"
          >
            <i className="h-full bg-good" style={{ width: `${share(storiesClosed)}%` }} />
            <i
              className="h-full bg-state-in-progress"
              style={{ width: `${share(storiesInProgress)}%` }}
            />
          </span>
        )}
        {tokens != null ? (
          <span data-testid={ids.tokens} className="whitespace-nowrap">
            <b className="text-ink">
              <EstimateTotal tokens={tokens} show="total" />
            </b>{' '}
            {nothingEstimated(tokens) ? (
              'tokens'
            ) : (
              <>
                tokens, <b className="tabular-nums text-ink">{formatTokens(tokens.left)}</b> left
              </>
            )}
          </span>
        ) : null}
        <span data-testid={ids.looseTasks} className="whitespace-nowrap">
          <b className="text-ink">{looseTasks}</b> loose {looseTasks === 1 ? 'task' : 'tasks'}
        </span>
      </div>
    </section>
  );
}
