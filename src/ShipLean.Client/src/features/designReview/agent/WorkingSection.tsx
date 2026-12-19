import type { DesignAgentDto } from '@shiplean/core/api/designReview';
import { useReview } from '../reviewState';
import { designReviewTestIds as ids } from '../testIds';
import { resolveBatchItems } from './batchItems';
import { batchSummary } from './batchText';
import { EndButton } from './EndButton';
import { ItemRow } from './ItemRow';

// While the agent works: the batch that is with it, and what arrived too late for it (those wait for the next batch).
export function WorkingSection({ agent }: { agent: DesignAgentDto }) {
  const { review } = useReview();
  const batch = [...agent.batches]
    .reverse()
    .find((b) => b.state === 'working' || b.state === 'sending');
  const late = resolveBatchItems(review, agent.nextBatch);
  const title =
    batch === undefined
      ? `${review.agentName} is working`
      : batch.returnedVersion !== null
        ? `${review.agentName} returned v${String(batch.returnedVersion)}`
        : `${review.agentName} is making v${String(batch.version + 1)}`;
  return (
    <>
      <div className="flex min-w-0 flex-wrap items-center gap-2 text-[length:var(--text-sm)]">
        <span
          aria-hidden
          className="size-2 flex-none rounded-full bg-notice shadow-[0_0_0_3px_color-mix(in_srgb,var(--color-notice)_25%,transparent)]"
        />
        <b data-testid={ids.agentStateWorking} className="font-semibold">
          {title}
        </b>
        {batch !== undefined && (
          <span className="text-[length:var(--text-xs)] text-ink-muted">{batch.sentLabel}</span>
        )}
        <EndButton label="Stop" testId={ids.agentStop} />
      </div>
      {batch !== undefined && (
        <p data-testid={ids.agentWhat} className="m-0 text-[length:var(--text-sm)] text-ink-muted">
          {batch.sentBy} sent {batchSummary(batch.answers, batch.comments, 'a batch')}. Anything
          added since then goes in the next batch.
        </p>
      )}
      {late.length > 0 && (
        <div data-testid={ids.agentLate} className="grid gap-1.5">
          <span className="text-[length:var(--text-2xs)] font-semibold uppercase tracking-wide text-ink-muted">
            Came too late for this batch
          </span>
          <div className="overflow-hidden rounded-control border border-edge bg-panel">
            {late.map((item) => (
              <ItemRow key={item.id} item={item} />
            ))}
          </div>
        </div>
      )}
    </>
  );
}
