import { useState } from 'react';
import { CommentIcon } from './ReviewIcons';
import { TabBody } from './TabBody';
import { TabCount } from './TabCount';
import { useReview } from './reviewState';
import { reviewTabs } from './reviewTabs';
import type { ReviewTab } from './reviewTabs';
import { designReviewTestIds as ids } from './testIds';
import { VersionGate } from './version/VersionGate';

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
// The click-to-comment toggle is a small button over the design, as the header's has no room on a phone.
export function ReviewSheets() {
  const { review, mode, setMode } = useReview();
  const [open, setOpen] = useState<ReviewTab | null>(null);
  const tabs = reviewTabs(review);
  const shown = open !== null ? tabs.find((tab) => tab.tab === open) : undefined;

  return (
    <>
      <button
        type="button"
        data-testid={ids.modeToggle}
        aria-pressed={mode}
        aria-label="Click to comment"
        className="btn absolute top-2 right-2 z-[4] size-(--touch-target) justify-center p-0 aria-pressed:border-signal aria-pressed:bg-signal-soft"
        onClick={() => setMode(!mode)}
      >
        <CommentIcon />
      </button>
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
            {tab.tab !== 'agent' && <TabCount count={tab.count} testId={countIds[tab.tab]} />}
            {tab.tab === 'agent' && tab.dot !== null && (
              <span
                data-testid={ids.tabAgentDot}
                className={`size-2 rounded-full ${tab.dot === 'run' ? 'bg-notice' : 'bg-alert'}`}
              />
            )}
          </button>
        ))}
      </div>
      {shown !== undefined && (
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
                className="btn ghost"
                onClick={() => setOpen(null)}
              >
                Close
              </button>
            </div>
            <div className="min-h-0 flex-1 overflow-auto">
              <VersionGate>
                <TabBody tab={shown.tab} />
              </VersionGate>
            </div>
          </aside>
        </>
      )}
    </>
  );
}
