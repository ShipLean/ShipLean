import { ApiRequestError } from '@shiplean/core/api/client';
import type { DesignCommentDto } from '@shiplean/core/api/designReview';
import { useQueryClient } from '@tanstack/react-query';
import { designReviewKey, useReopenComment } from '../../designReviewQueries';
import { useReview } from '../../reviewState';
import { designReviewTestIds as ids } from '../../testIds';

// Open again on a resolved row. A 409 means it is already open: refetch quietly. Other errors show inline (a phone's sheets sit
// above toasts).
export function ReopenButton({ comment }: { comment: DesignCommentDto }) {
  const { projectId, itemKey, review, setSelectedId } = useReview();
  const client = useQueryClient();
  const reopen = useReopenComment(projectId, itemKey, review.design.name);
  const failed =
    reopen.isError && !(reopen.error instanceof ApiRequestError && reopen.error.status === 409);
  return (
    <span className="flex flex-wrap items-center gap-2">
      <button
        type="button"
        data-testid={ids.pinReopen}
        className="btn touch:min-h-(--touch-target)"
        disabled={reopen.isPending}
        onClick={() =>
          reopen.mutate(
            { workItemId: review.feature.id, commentId: comment.id },
            {
              // Open again selects it, as the prototype does: it opens on its card (or in the list on a phone).
              onSuccess: () => setSelectedId(comment.id),
              onError: (error) => {
                if (error instanceof ApiRequestError && error.status === 409)
                  void client.invalidateQueries({
                    queryKey: designReviewKey(projectId, itemKey, review.design.name),
                  });
              },
            },
          )
        }
      >
        Open again
      </button>
      {failed && (
        <span
          data-testid={ids.pinReopenError}
          role="alert"
          className="text-[length:var(--text-xs)] text-alert"
        >
          This comment couldn&apos;t be opened again. Try again.
        </span>
      )}
    </span>
  );
}
