import { agentPanelTestIds as ids } from './testIds';

/** What a capacity end offers: start a new session on the connection that was full. Nothing retries by itself. */
export interface SessionRetry {
  pending: boolean;
  onRetry: () => void;
}

export function RetryButton({
  connectionName,
  retry,
}: {
  connectionName: string;
  retry: SessionRetry;
}) {
  return (
    <div className="flex flex-wrap items-center gap-x-3 gap-y-2 pt-1">
      <button
        type="button"
        data-testid={ids.retry}
        disabled={retry.pending}
        onClick={retry.onRetry}
        className="h-[var(--control-height)] rounded-control border border-edge bg-panel px-3 text-[length:var(--text-sm)] touch:min-h-[var(--touch-target)] hover:bg-signal-soft focus-visible:outline-2 focus-visible:outline-signal disabled:opacity-60"
      >
        Retry
      </button>
      <span
        data-testid={ids.retryNote}
        className="min-w-0 text-[length:var(--text-xs)] text-ink-muted"
      >
        Starts a new session on {connectionName}. ShipLean doesn’t retry by itself.
      </span>
    </div>
  );
}
