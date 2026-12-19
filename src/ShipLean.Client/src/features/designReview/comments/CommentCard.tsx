import { designReviewTestIds as ids } from '../testIds';
import { useReview } from '../reviewState';

// TODO: placeholder until the comment card (the composer with Post and Cancel, and the part's thread) replaces it. The quote is text only.
export function CommentCard() {
  const { pick, setPick } = useReview();
  if (pick === null) return null;
  return (
    <div
      data-testid={ids.card}
      className="grid gap-2 rounded-frame border border-edge bg-panel p-3 shadow-[var(--shadow-dialog)]"
    >
      <div className="flex min-w-0 items-center gap-2 text-[length:var(--text-xs)] text-ink-muted">
        <q data-testid={ids.cardQuote} className="min-w-0 truncate">
          {pick.anchor.quote || pick.anchor.name || pick.anchor.selector}
        </q>
        <button
          type="button"
          aria-label="Close"
          data-testid={ids.cardClose}
          className="ml-auto size-[22px] rounded-control text-base leading-none"
          onClick={() => setPick(null)}
        >
          ×
        </button>
      </div>
    </div>
  );
}
