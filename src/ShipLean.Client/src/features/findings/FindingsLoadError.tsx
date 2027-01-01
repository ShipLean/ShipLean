import { findingsTestIds as ids } from './testIds';

export function FindingsLoadError({ onRetry }: { onRetry: () => void }) {
  return (
    <section data-testid={ids.error} className="grid justify-items-start gap-2 p-6">
      <h2 className="m-0 text-[length:var(--text-lg)] font-semibold">Could not load Findings</h2>
      <p className="m-0 text-ink-muted">The numbers did not load. Try again in a moment.</p>
      <button
        type="button"
        data-testid={ids.retry}
        className="btn-ghost touch:min-h-(--touch-target)"
        onClick={onRetry}
      >
        Retry
      </button>
    </section>
  );
}
