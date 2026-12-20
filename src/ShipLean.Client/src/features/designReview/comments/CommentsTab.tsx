import { useState } from 'react';
import { useReview } from '../reviewState';
import { designReviewTestIds as ids } from '../testIds';
import { PinRow } from './list/PinRow';

// Every comment of the design: the open ones in the order of their pins, the ones the frame can't place in this version marked
// Outdated (D23, worked out from the frame's `pins` report, nothing stored), then the resolved ones behind Show/Hide. Pins are
// sent to the frame by ReviewFrame; this list only selects (the frame goes to the part on click).
export function CommentsTab() {
  const { review, missingIds, shownVersion } = useReview();
  const open = review.comments.filter((comment) => comment.resolved === null);
  const placed = open.filter((comment) => !missingIds.includes(comment.id));
  const outdated = open.filter((comment) => missingIds.includes(comment.id));
  const resolved = review.comments.filter((comment) => comment.resolved !== null);
  const inThisVersion = resolved.every((comment) => comment.resolved?.inVersion === shownVersion);
  // Open by default when something was resolved in the shown version; worked out again whenever the shown version changes, and
  // the person's own Show/Hide holds only for the version it was made in.
  const [choice, setChoice] = useState<{ version: number; shown: boolean } | null>(null);
  const shown =
    choice?.version === shownVersion
      ? choice.shown
      : resolved.some((comment) => comment.resolved?.inVersion === shownVersion);

  if (review.comments.length === 0) {
    return (
      <p data-testid={ids.commentsEmpty} className="m-0 p-3 text-sm text-ink-muted">
        No open comments. Click any part of the design to comment on it, or select some text.
      </p>
    );
  }
  return (
    <div data-testid={ids.pinsList}>
      {open.length === 0 && (
        <p data-testid={ids.commentsEmpty} className="m-0 p-3 text-sm text-ink-muted">
          No open comments. Click any part of the design to comment on it, or select some text.
        </p>
      )}
      {placed.map((comment) => (
        <PinRow key={comment.id} comment={comment} />
      ))}
      {outdated.length > 0 && (
        <div data-testid={ids.outdatedList}>
          {outdated.map((comment) => (
            <div key={comment.id} data-testid={ids.outdatedRow}>
              <PinRow comment={comment} outdated />
            </div>
          ))}
        </div>
      )}
      {resolved.length > 0 && (
        <>
          <div className="sticky top-0 z-[2] flex min-h-[30px] items-center gap-2 border-y border-edge bg-sunken/60 px-3 py-1">
            <span
              data-testid={ids.resolvedHeader}
              className="text-[length:var(--text-xs)] font-semibold tracking-wide text-ink-muted uppercase"
            >
              {inThisVersion ? `Resolved in v${String(shownVersion)}` : 'Resolved'}
            </span>
            <span className="text-[length:var(--text-xs)] text-ink-muted">{resolved.length}</span>
            <button
              type="button"
              data-testid={ids.resolvedToggle}
              aria-expanded={shown}
              className="ml-auto cursor-pointer border-0 bg-transparent p-0 text-[length:var(--text-xs)] text-signal underline touch:inline-flex touch:min-h-[var(--touch-target)] touch:min-w-[var(--touch-target)] touch:items-center touch:justify-center"
              onClick={() => setChoice({ version: shownVersion, shown: !shown })}
            >
              {shown ? 'Hide' : 'Show'}
            </button>
          </div>
          {shown && resolved.map((comment) => <PinRow key={comment.id} comment={comment} />)}
        </>
      )}
    </div>
  );
}
