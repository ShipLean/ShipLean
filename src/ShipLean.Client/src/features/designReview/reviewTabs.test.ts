import { describe, expect, it } from 'vitest';
import { reviewStates } from './ct/stubReview';
import { reviewTabs } from './reviewTabs';

describe('reviewTabs', () => {
  it('reviewTabs_WhenAnswersWaitForConfirm_ShouldCountThemInTheWarnTone', () => {
    const answers = reviewTabs(reviewStates.rest(), 2)[0];
    expect(answers.count).toBe(2);
    expect(answers.tone).toBe('warn');
  });

  it('reviewTabs_WhenNothingWaits_ShouldCountUnsettledAsksInTheGreyTone', () => {
    const answers = reviewTabs(reviewStates.rest())[0];
    expect(answers.count).toBe(3);
    expect(answers.tone).toBe('plain');
  });
});
