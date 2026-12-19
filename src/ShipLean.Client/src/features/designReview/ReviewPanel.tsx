import { useState } from 'react';
import { ReviewHeader } from './ReviewHeader';
import { TabBody } from './TabBody';
import { TabCount } from './TabCount';
import { useReview } from './reviewState';
import { reviewTabs } from './reviewTabs';
import type { ReviewTab } from './reviewTabs';
import { designReviewTestIds as ids } from './testIds';
import { VersionGate } from './version/VersionGate';

const tabIds = {
  answers: [ids.tabAnswers, ids.tabAnswersCount],
  comments: [ids.tabComments, ids.tabCommentsCount],
  agent: [ids.tabAgent, ids.tabAgentDot],
} as const;

// The panel beside the design: the header, then the tabs. The Agent tab is there only when the project has an agent connection.
export function ReviewPanel() {
  const { review } = useReview();
  const [chosen, setChosen] = useState<ReviewTab>('answers');
  const tabs = reviewTabs(review);
  const active = tabs.some((tab) => tab.tab === chosen) ? chosen : 'answers';

  return (
    <aside
      aria-label="Review"
      data-testid={ids.panel}
      className="flex min-h-0 flex-col border-l border-edge bg-panel"
    >
      <ReviewHeader />
      <VersionGate>
        <div role="tablist" data-testid={ids.tabs} className="flex flex-none border-b border-edge">
          {tabs.map((tab) => (
            <button
              key={tab.tab}
              type="button"
              role="tab"
              aria-selected={tab.tab === active}
              data-testid={tabIds[tab.tab][0]}
              className="inline-flex h-9 flex-1 items-center justify-center gap-1.5 border-0 border-b-2 border-transparent bg-transparent text-[length:var(--text-sm)] text-ink-muted aria-selected:border-signal aria-selected:font-semibold aria-selected:text-ink"
              onClick={() => setChosen(tab.tab)}
            >
              {tab.label}
              {tab.tab === 'agent' ? (
                tab.dot !== null && (
                  <span
                    data-testid={ids.tabAgentDot}
                    className={`size-2 rounded-full ${tab.dot === 'run' ? 'bg-notice' : 'bg-alert'}`}
                  />
                )
              ) : (
                <TabCount count={tab.count} testId={tabIds[tab.tab][1]} />
              )}
            </button>
          ))}
        </div>
        <div className="min-h-0 flex-1 overflow-auto">
          <TabBody tab={active} />
        </div>
      </VersionGate>
    </aside>
  );
}
