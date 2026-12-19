import { useReview } from '../reviewState';
import { designReviewTestIds as ids } from '../testIds';
import { pinNumber } from './pinNumbers';
import { Composer } from './card/Composer';
import { Thread } from './thread/Thread';

// The card beside a part (D14), or in the Comments sheet on a phone. With a part picked it is the composer; otherwise it shows the
// thread of the selected comment. Page-supplied text (quote, name) is text only.
export function CommentCard({ gone = false }: { gone?: boolean }) {
  const { pick, selectedId, setSelectedId, review } = useReview();
  const selected = pick === null ? review.comments.find((c) => c.id === selectedId) : undefined;
  if (pick === null && selected === undefined) return null;
  const pin = selected === undefined ? 0 : pinNumber(review.comments, selected.id);

  return (
    <div
      data-testid={ids.card}
      className="grid gap-2 rounded-frame border border-edge bg-panel p-3 shadow-[var(--shadow-dialog)] touch:rounded-none touch:border-0 touch:border-b touch:border-b-signal touch:bg-[color-mix(in_srgb,var(--color-signal-soft)_60%,var(--color-panel))] touch:px-3 touch:py-2.5 touch:shadow-none"
    >
      {selected !== undefined ? (
        <>
          <span className="flex min-w-0 items-center gap-2 text-[length:var(--text-sm)] text-ink-muted">
            {pin > 0 && (
              <span
                data-testid={ids.threadPin}
                className="grid size-5 flex-none place-items-center rounded-full bg-signal text-[11px] font-bold text-signal-ink"
              >
                {pin}
              </span>
            )}
            <span data-testid={ids.threadAnchor} className="min-w-0 truncate">
              {selected.anchor.quote || selected.anchor.name || selected.anchor.selector}
            </span>
            <button
              type="button"
              aria-label="Close"
              data-testid={ids.cardClose}
              className="ml-auto size-[22px] flex-none rounded-control text-base leading-none"
              onClick={() => setSelectedId(null)}
            >
              ×
            </button>
          </span>
          <Thread key={selected.id} comment={selected} />
        </>
      ) : (
        <Composer gone={gone} />
      )}
    </div>
  );
}
