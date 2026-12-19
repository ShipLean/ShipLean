import type { DesignAskDto } from '@shiplean/core/api/designReview';
import { DESIGN_REVIEW_LIMITS } from '@shiplean/core/api/designReview';
import type { PendingChoice } from '../reviewState';

export interface PendingView {
  choice: PendingChoice;
  /** The ask this answers (a decision or question the design names), or null: it goes with the next batch. */
  ask: DesignAskDto | null;
  /** What the panel shows and records: the ask's own option text, or the person's own words (the full value). */
  shown: string;
  recommended: boolean;
}

const cutLabel = (text: string) => text.slice(0, DESIGN_REVIEW_LIMITS.choiceLabel);

// A choice's text comes from the ask's options for its value, never from the page's label. Own words show in full.
export function viewPending(choice: PendingChoice, asks: readonly DesignAskDto[]): PendingView {
  const ask = asks.find((candidate) => candidate.ref === choice.q) ?? null;
  if (ask === null) {
    return { choice, ask, shown: choice.value, recommended: false };
  }
  const option = ask.options.find((candidate) => candidate.value === choice.value);
  return {
    choice,
    ask,
    shown: option?.label ?? choice.value,
    recommended: option?.value === 'recommended',
  };
}

/** The label sent with a confirmed answer: the ask's option text, or for own words and none-answers a value cut to the label limit. */
export const recordedLabel = (view: PendingView): string =>
  view.ask === null
    ? cutLabel(view.choice.label.trim() === '' ? view.choice.value : view.choice.label)
    : cutLabel(view.shown);
