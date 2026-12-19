import type { DesignReviewDto } from '@shiplean/core/api/designReview';

export type ReviewTab = 'answers' | 'comments' | 'agent';

export interface TabInfo {
  tab: ReviewTab;
  label: string;
  count: number;
  /** warn while answers wait for Confirm (the Answers tab); otherwise the grey count. */
  tone: 'warn' | 'plain';
  /** The Agent tab's dot: running or failing. */
  dot: 'run' | 'bad' | null;
}

// The tabs the review shows: Agent only when the project has an agent connection (D16). Counts are what still needs a person (answers waiting for Confirm come first, in the warn tone):
// asks nobody has settled, and open comments.
export function reviewTabs(review: DesignReviewDto, pendingAnswers = 0): TabInfo[] {
  const tabs: TabInfo[] = [
    {
      tab: 'answers',
      label: 'Answers',
      count:
        pendingAnswers > 0
          ? pendingAnswers
          : review.asks.filter((ask) => ask.settledLabel === null).length,
      tone: pendingAnswers > 0 ? 'warn' : 'plain',
      dot: null,
    },
    {
      tab: 'comments',
      label: 'Comments',
      count: review.comments.filter((comment) => comment.resolved === null).length,
      tone: 'plain',
      dot: null,
    },
  ];
  if (review.agent !== null) {
    const state = review.agent.state;
    tabs.push({
      tab: 'agent',
      label: 'Agent',
      count: 0,
      tone: 'plain',
      dot: state === 'working' ? 'run' : state === 'refused' || state === 'failed' ? 'bad' : null,
    });
  }
  return tabs;
}
