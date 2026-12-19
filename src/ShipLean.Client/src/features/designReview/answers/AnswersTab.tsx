import { useEffect, useMemo, useSyncExternalStore } from 'react';
import { DESIGN_REVIEW_LIMITS } from '@shiplean/core/api/designReview';
import type { ParentMessage } from '../frame/frameMessages';
import { useReview } from '../reviewState';
import { designReviewTestIds as ids } from '../testIds';
import { AskRow } from './AskRow';
import { PendingAnswerRow } from './PendingAnswerRow';
import { viewPending } from './answerText';
import type { PendingView } from './answerText';
import { pendingStoreFor } from './pendingStore';

type AnswersMap = Extract<ParentMessage, { type: 'answers' }>['answers'];

// The asks the design names, with the answer a person picked in the design waiting for Confirm (D9). A choice from the frame becomes
// the pending answer for its question (the newest wins). The page can't confirm: only the button here records anything.
// TODO: a choice made while another tab is open is turned into a pending answer when this tab opens, and the frame is told about
// settled asks only while it is open; the review frame should switch to this tab on a choice, as the prototype does.
export function AnswersTab() {
  const { review, lastChoice, send, frameReady, setPendingAnswers } = useReview();
  const store = pendingStoreFor(send);
  const pending = useSyncExternalStore(store.subscribe, store.get);
  const connected = review.agent !== null;

  useEffect(() => {
    if (lastChoice === null) return;
    const ask = review.asks.find((candidate) => candidate.ref === lastChoice.q);
    store.ingest(lastChoice, ask !== undefined ? ask.settledLabel === null : connected);
  }, [lastChoice, store, review.asks, connected]);

  // Waiting answers: for an ask that is still open, or a choice that names none while an agent can take the next batch.
  const views = useMemo(
    () =>
      pending
        .map((choice) => viewPending(choice, review.asks))
        .filter((view) => (view.ask === null ? connected : view.ask.settledLabel === null)),
    [pending, review.asks, connected],
  );

  useEffect(() => setPendingAnswers(views.length), [views.length, setPendingAnswers]);

  const frameAnswers = useMemo(() => {
    const map: AnswersMap = {};
    for (const ask of review.asks) {
      if (ask.settledLabel === null) continue;
      const answer = review.answers.find((candidate) => candidate.question === ask.ref);
      map[ask.ref] = { value: answer?.value ?? '', label: ask.settledLabel, done: true };
    }
    for (const view of views) {
      if (view.choice.q === null) continue;
      map[view.choice.q] = {
        value: view.choice.value,
        label: view.shown.slice(0, DESIGN_REVIEW_LIMITS.choiceLabel),
        done: false,
      };
    }
    return map;
  }, [review.asks, review.answers, views]);
  // frameReady changing means the frame is a new document and wants the map again.
  useEffect(() => {
    send({ sl: 1, type: 'answers', answers: frameAnswers });
  }, [frameAnswers, frameReady, send]);

  const done = (view: PendingView) => store.remove(view.choice);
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
      {waiting.map((view) => (
        <PendingAnswerRow key={view.choice.q} view={view} onDone={done} />
      ))}
      {next.map((view) => (
        <PendingAnswerRow
          key={`${view.choice.q ?? ''}~${view.choice.value}`}
          view={view}
          onDone={done}
        />
      ))}
      {others.map((ask) => (
        <AskRow
          key={ask.ref}
          ask={ask}
          settled={review.answers.find((answer) => answer.question === ask.ref) ?? null}
        />
      ))}
    </div>
  );
}
