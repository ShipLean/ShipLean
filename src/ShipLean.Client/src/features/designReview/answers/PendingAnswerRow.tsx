import { ApiRequestError } from '@shiplean/core/api/client';
import { useQueryClient } from '@tanstack/react-query';
import { designReviewKey, useConfirmAnswer } from '../designReviewQueries';
import { useReview } from '../reviewState';
import { designReviewTestIds as ids } from '../testIds';
import { recordedLabel } from './answerText';
import type { PendingView } from './answerText';

// An answer picked in the design that waits for Confirm. Confirm posts it (nothing is posted before), Clear drops it. A confirm that
// loses a race with a settle (409) refetches quietly: the ask then shows as settled, with no error.
export function PendingAnswerRow({
  view,
  onDone,
  onConfirmed,
}: {
  view: PendingView;
  onDone: (view: PendingView) => void;
  onConfirmed: (view: PendingView) => void;
}) {
  const { projectId, itemKey, review, shownDesign } = useReview();
  const client = useQueryClient();
  const confirm = useConfirmAnswer(projectId, itemKey, review.design.name);
  const settledByOther = confirm.error instanceof ApiRequestError && confirm.error.status === 409;

  const post = () =>
    confirm.mutate(
      {
        workItemId: review.feature.id,
        request: {
          designName: review.design.name,
          attachmentId: shownDesign.attachmentId,
          question: view.choice.q,
          value: view.choice.value,
          label: recordedLabel(view),
        },
      },
      {
        onSuccess: () => {
          // Only the pick that was posted goes: one made again during the post is a newer answer.
          onDone(view);
          onConfirmed(view);
        },
        onError: (error) => {
          if (error instanceof ApiRequestError && error.status === 409) {
            void client.invalidateQueries({
              queryKey: designReviewKey(projectId, itemKey, review.design.name),
            });
          }
        },
      },
    );

  return (
    <div
      data-testid={ids.answerRow}
      data-state="picked"
      className="grid w-full grid-cols-[34px_minmax(0,1fr)_auto] items-start gap-x-2 gap-y-0.5 border-b border-edge/60 bg-caution/10 px-3 py-2.5 shadow-[inset_3px_0_0_var(--color-caution)]"
    >
      <span
        data-testid={ids.answerRef}
        className="justify-self-start rounded-[4px] border border-caution bg-caution/15 px-[5px] font-mono text-[10px] leading-4 font-bold"
      >
        {view.ask?.ref ?? '·'}
      </span>
      <span data-testid={ids.answerText} className="text-[length:var(--text-sm)] text-ink-muted">
        {view.ask?.text ??
          (review.agent !== null
            ? 'Goes with the next batch to the agent'
            : 'Not a decision or question in this design')}
      </span>
      <span />
      <span
        data-testid={ids.answerLabel}
        className="col-span-2 col-start-2 text-[length:var(--text-md)] font-semibold break-words whitespace-pre-wrap touch:text-[length:var(--text-body-touch)]"
      >
        {view.shown}
      </span>
      <span
        data-testid={ids.answerPending}
        className="col-span-2 col-start-2 flex flex-wrap items-center gap-1.5 text-[length:var(--text-xs)] text-ink-muted"
      >
        You picked this
        {view.recommended && (
          <span className="rounded-full bg-signal-soft px-1.5 text-signal">Recommended</span>
        )}
        {view.ask === null && view.choice.label !== '' && (
          <span>Page label: {view.choice.label}</span>
        )}
      </span>
      <span className="col-span-2 col-start-2 flex items-center gap-1.5 pt-1.5">
        <button
          type="button"
          data-testid={ids.answerConfirm}
          className="btn-signal touch:min-h-(--touch-target)"
          disabled={confirm.isPending}
          onClick={post}
        >
          Confirm answer
        </button>
        <button
          type="button"
          data-testid={ids.answerDiscard}
          className="btn-plain"
          disabled={confirm.isPending}
          onClick={() => onDone(view)}
        >
          Clear
        </button>
      </span>
      {confirm.isError && !settledByOther && (
        <span className="col-span-2 col-start-2 flex items-center gap-2 pt-1">
          <span data-testid={ids.answerError} className="text-[length:var(--text-xs)] text-alert">
            This answer couldn&apos;t be recorded.
          </span>
          <button type="button" data-testid={ids.answerRetry} className="btn-plain" onClick={post}>
            Retry
          </button>
        </span>
      )}
    </div>
  );
}
