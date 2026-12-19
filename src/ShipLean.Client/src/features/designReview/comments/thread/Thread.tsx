import type { DesignCommentDto } from '@shiplean/core/api/designReview';
import { designReviewTestIds as ids } from '../../testIds';

// E3 fills this: the comment with its replies and Reply, Resolve and Reopen. The card and E4's outdated list both mount it.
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
