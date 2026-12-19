import { createPortal } from 'react-dom';
import { CommentCard } from './comments/CommentCard';
import { CommentIcon } from './ReviewIcons';
import { TabBody } from './TabBody';
import { TabCount } from './TabCount';
import { useReview } from './reviewState';
import { reviewTabs } from './reviewTabs';
import { designReviewTestIds as ids } from './testIds';

const barIds = {
  answers: ids.mobileAnswers,
  comments: ids.mobileComments,
  agent: ids.mobileAgent,
} as const;
const countIds = {
  answers: ids.tabAnswersCount,
  comments: ids.tabCommentsCount,
  agent: ids.tabAgentDot,
} as const;

// At 900px and below the panel is a bar of buttons under the design, one per tab, and each opens a sheet from the bottom.
// The click-to-comment toggle sits at the end of the viewer's header row (`toggleSlot`), as the panel's header has no room on a
// phone. A picked part's card goes at the top of the Comments sheet, not over the design.
export function ReviewSheets({ toggleSlot }: { toggleSlot: HTMLElement | null }) {
  const {
    review,
    mode,
    setMode,
    sheet: open,
    setSheet: setOpen,
    pick,
    trackedRect,
    awaitingRect,
    pendingAnswers,
    setBannerSlot,
  } = useReview();
  const tabs = reviewTabs(review, pendingAnswers);
  const shown = open !== null ? tabs.find((tab) => tab.tab === open) : undefined;

  return (
    <>
      {toggleSlot !== null &&
        createPortal(
          <button
            type="button"
            data-testid={ids.modeToggle}
            aria-pressed={mode}
            aria-label="Click to comment"
            className="btn size-(--touch-target) justify-center p-0 aria-pressed:border-signal aria-pressed:bg-signal-soft"
            onClick={() => setMode(!mode)}
          >
            <CommentIcon />
          </button>,
          toggleSlot,
        )}
      <div
        data-testid={ids.mobileBar}
        className="grid flex-none gap-1.5 border-t border-edge bg-panel px-2 pt-1.5 pb-[calc(6px+env(safe-area-inset-bottom))]"
        style={{ gridTemplateColumns: `repeat(${String(tabs.length)}, 1fr)` }}
      >
        {tabs.map((tab) => (
          <button
            key={tab.tab}
            type="button"
            data-testid={barIds[tab.tab]}
            className="btn h-10 justify-center gap-1.5"
            onClick={() => setOpen(tab.tab)}
          >
            {tab.label}
            {tab.tab !== 'agent' && (
              <TabCount count={tab.count} tone={tab.tone} testId={countIds[tab.tab]} />
            )}
            {tab.tab === 'agent' && tab.dot !== null && (
              <span
                data-testid={ids.tabAgentDot}
                className={`size-2 rounded-full ${tab.dot === 'run' ? 'bg-notice' : 'bg-alert'}`}
              />
            )}
          </button>
        ))}
      </div>
      {shown !== undefined &&
        // In a portal to the body, so the shade and the sheet sit above the app bar but below the app's own dialogs and toasts are not hidden by the viewer.
        createPortal(
          <>
            <div
              data-testid={ids.sheetShade}
              className="fixed inset-0 z-[65] bg-[rgb(10_16_28/0.45)]"
              onClick={() => setOpen(null)}
            />
            <aside
              aria-label="Review"
              data-testid={ids.sheet}
              className="fixed inset-x-0 bottom-0 z-[70] flex max-h-[78dvh] flex-col overflow-hidden rounded-t-frame border-edge bg-panel"
            >
              <div className="flex min-h-11 flex-none items-center gap-2 border-b border-edge px-3 py-1.5">
                <b data-testid={ids.sheetTitle} className="flex-1 text-[length:var(--text-md)]">
                  {shown.label}
                </b>
                <button
                  type="button"
                  data-testid={ids.sheetClose}
                  className="cursor-pointer rounded-control border-0 bg-transparent px-2 py-1 text-ink-muted hover:bg-sunken hover:text-ink touch:min-h-[var(--touch-target)] touch:min-w-[var(--touch-target)]"
                  onClick={() => setOpen(null)}
                >
                  Close
                </button>
              </div>
              <div className="min-h-0 flex-1 overflow-auto">
                <div
                  ref={setBannerSlot}
                  data-testid={ids.versionBannerSlot}
                  className="empty:hidden"
                />
                {shown.tab === 'comments' && pick !== null && (
                  <CommentCard gone={!awaitingRect && trackedRect === null} />
                )}
                <TabBody tab={shown.tab} />
              </div>
            </aside>
          </>,
          document.body,
        )}
    </>
  );
}
