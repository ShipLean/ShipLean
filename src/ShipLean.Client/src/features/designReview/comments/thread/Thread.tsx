import type { DesignCommentDto } from '@shiplean/core/api/designReview';
import { designReviewTestIds as ids } from '../../testIds';

// TODO: placeholder until the thread (replies, Reply, Resolve and Reopen) replaces it. The card and the outdated list both mount it.
// Page-supplied text (the anchor's name, quote, snippet) is text only.
export function Thread({ comment }: { comment: DesignCommentDto }) {
  return (
    <div data-testid={ids.thread}>
      <p data-testid={ids.threadBody} className="m-0 text-[length:var(--text-sm)]">
        {comment.body}
      </p>
    </div>
  );
}
