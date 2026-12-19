import { useState } from 'react';
import { useEndSession } from '../designReviewQueries';
import { useReview } from '../reviewState';
import { designReviewTestIds as ids } from '../testIds';
import { useTouchLayout } from '../useTouchLayout';

// Ends the design's agent session (Stop while it works, End session while it waits). On a phone the sheet sits above dialogs and
// toasts, so it confirms inline in the sheet and its error shows in the tab, never as a toast.
export function EndButton({
  label,
  testId,
  onEnded,
}: {
  label: string;
  testId: string;
  onEnded?: () => void;
}) {
  const { projectId, itemKey, review } = useReview();
  const touch = useTouchLayout();
  const [confirming, setConfirming] = useState(false);
  const end = useEndSession(projectId, itemKey, review.design.name);
  // The read after End drops this button, so a per-call callback would never run; the promise outlives it and the parent's does.
  const run = () => {
    end
      .mutateAsync({ workItemId: review.feature.id, request: { designName: review.design.name } })
      .then(onEnded)
      .catch(() => undefined)
      .finally(() => setConfirming(false));
  };

  return (
    <span
      className={`ml-auto flex flex-wrap items-center justify-end gap-1.5 ${touch && confirming ? 'basis-full' : ''}`}
    >
      {end.isError && (
        <span
          data-testid={ids.agentError}
          role="alert"
          className="text-[length:var(--text-xs)] text-alert"
        >
          {end.error.message}
        </span>
      )}
      {touch && confirming ? (
        <>
          <span className="text-[length:var(--text-sm)]">End this session?</span>
          <button
            type="button"
            data-testid={testId}
            className="btn-ghost touch:min-h-(--touch-target)"
            disabled={end.isPending}
            onClick={run}
          >
            Yes, {label.toLowerCase()}
          </button>
          <button type="button" className="btn-plain" onClick={() => setConfirming(false)}>
            Cancel
          </button>
        </>
      ) : (
        <button
          type="button"
          data-testid={testId}
          className="btn-ghost touch:min-h-(--touch-target)"
          disabled={end.isPending}
          onClick={touch ? () => setConfirming(true) : run}
        >
          {label}
        </button>
      )}
    </span>
  );
}
