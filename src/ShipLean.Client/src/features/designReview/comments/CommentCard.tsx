import { designReviewTestIds as ids } from '../testIds';
import { useReview } from '../reviewState';

// E3 fills this: the card beside the picked part, where the comment is written. The quote is text only.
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
