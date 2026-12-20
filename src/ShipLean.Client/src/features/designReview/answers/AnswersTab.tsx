import { useMemo, useState } from 'react';
import { showToast } from '../../../components/toastStore';
import { livePending, useReview } from '../reviewState';
import { designReviewTestIds as ids } from '../testIds';
import { useTouchLayout } from '../useTouchLayout';
import { AskRow } from './AskRow';
import { PendingAnswerRow } from './PendingAnswerRow';
import { viewPending } from './answerText';
import type { PendingView } from './answerText';
import { settledAnswer } from './frameAnswers';

// The asks the design names, with the answer a person picked in the design waiting for Confirm (D9). The picks live in the review
// state (a choice switches to this tab, but the count and the frame's map don't depend on it being open) and the frame's `answers`
// are sent from ReviewFrame. The page can't confirm: only the button here records anything.
export function AnswersTab() {
  const { review, itemKey, pending, removeChoice } = useReview();
  const touch = useTouchLayout();
  // On a phone toasts sit under the open sheet, so the confirmation shows in the sheet instead.
  const [confirmed, setConfirmed] = useState<string | null>(null);

  const views = useMemo(
    () => livePending(pending, review.asks).map((choice) => viewPending(choice, review.asks)),
    [pending, review.asks],
  );

  const done = (view: PendingView) => removeChoice(view.choice, view.choice.value);
  const onConfirmed = (view: PendingView) => {
    const message =
      view.ask === null
        ? `Answer recorded on ${itemKey}`
        : `${view.ask.ref} answered on ${itemKey}`;
    if (touch) setConfirmed(message);
    else showToast(message);
  };
  const waiting = views.filter((view) => view.ask !== null);
  const waitingRefs = new Set(waiting.map((view) => view.ask?.ref));
  const others = review.asks.filter((ask) => !waitingRefs.has(ask.ref));
  const next = views.filter((view) => view.ask === null);

  if (review.asks.length === 0 && next.length === 0) {
    return (
      <p data-testid={ids.answersEmpty} className="m-0 p-3 text-sm text-ink-muted">
        This design doesn&apos;t name a decision or question.
      </p>
    );
  }
  return (
    <div data-testid={ids.answersList}>
      {confirmed !== null && (
        <p
          data-testid={ids.answerConfirmed}
          role="status"
          className="m-0 border-b border-edge/60 bg-good/10 px-3 py-2 text-[length:var(--text-sm)]"
        >
          {confirmed}
        </p>
      )}
      {waiting.map((view) => (
        <PendingAnswerRow key={view.choice.q} view={view} onDone={done} onConfirmed={onConfirmed} />
      ))}
      {next.map((view) => (
        <PendingAnswerRow
          key={`${view.choice.q ?? ''}~${view.choice.value}`}
          view={view}
          onDone={done}
          onConfirmed={onConfirmed}
        />
      ))}
      {others.map((ask) => (
        <AskRow key={ask.ref} ask={ask} settled={settledAnswer(review.answers, ask.ref)} />
      ))}
    </div>
  );
}
