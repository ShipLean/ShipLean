import type { DesignReviewDto } from '@shiplean/core/api/designReview';

export type ReviewTab = 'answers' | 'comments' | 'agent';

export interface TabInfo {
  tab: ReviewTab;
  label: string;
  count: number;
  /** The Agent tab's dot: running or failing. */
  dot: 'run' | 'bad' | null;
}

// The tabs the review shows: Agent only when the project has an agent connection (D16). Counts are what still needs a person:
// asks nobody has settled, and open comments.
export function reviewTabs(review: DesignReviewDto): TabInfo[] {
  const tabs: TabInfo[] = [
    {
      tab: 'answers',
      label: 'Answers',
      count: review.asks.filter((ask) => ask.settledLabel === null).length,
      dot: null,
    },
    {
      tab: 'comments',
      label: 'Comments',
      count: review.comments.filter((comment) => comment.resolved === null).length,
      dot: null,
    },
  ];
  if (review.agent !== null) {
    const state = review.agent.state;
    tabs.push({
      tab: 'agent',
      label: 'Agent',
      count: 0,
      dot: state === 'working' ? 'run' : state === 'refused' || state === 'failed' ? 'bad' : null,
    });
  }
  return tabs;
}
