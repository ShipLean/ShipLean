import type { DesignBatchDto } from '@shiplean/core/api/designReview';
import { designReviewTestIds as ids } from '../testIds';
import { batchStateLabel, plural } from './batchText';

// The batches sent so far, newest first. A batch's detail is the relay's message or the parser's reason, shown as text.
export function BatchHistory({ batches }: { batches: readonly DesignBatchDto[] }) {
  if (batches.length === 0) return null;
  return (
    <div data-testid={ids.agentBatches} className="grid gap-1.5">
      <span className="text-[length:var(--text-2xs)] font-semibold uppercase tracking-wide text-ink-muted">
        Batches
      </span>
      {[...batches].reverse().map((batch) => (
        <div
          key={batch.id}
          data-testid={ids.agentBatch}
          data-state={batch.state}
          className="grid gap-0.5 rounded-control border border-edge bg-panel px-2.5 py-1.5 text-[length:var(--text-sm)]"
        >
          <span className="flex flex-wrap items-baseline gap-x-2">
            <b className="font-semibold">{batchStateLabel(batch)}</b>
            <span className="text-[length:var(--text-xs)] text-ink-muted">
              v{batch.version} · {batch.sentBy} · {batch.sentLabel}
              {batch.items > 0 && ` · ${plural(batch.items, 'item', 'items')}`}
              {batch.returnedVersion !== null && ` · v${String(batch.returnedVersion)}`}
            </span>
          </span>
          {batch.detail !== null && (
            <span className="break-words text-[length:var(--text-xs)] text-ink-muted">
              {batch.detail}
            </span>
          )}
        </div>
      ))}
    </div>
  );
}
