import type { DesignReviewDto } from '@shiplean/core/api/designReview';

/** One id of the agent's batch lists, read from the review: an answer, a comment or a reply. */
export interface BatchItem {
  id: string;
  /** What the checkbox row's chip shows: the ask's ref, or the comment's pin number. */
  kind: 'answer' | 'comment';
  chip: string;
  text: string;
}

const firstName = (author: string) => author.split(' ')[0];

// The ids in `nextBatch` and `olderOpen` name answers, comments and replies (C1). Pin numbers are the comment's place in the read.
export function resolveBatchItems(review: DesignReviewDto, ids: readonly string[]): BatchItem[] {
  const items: BatchItem[] = [];
  for (const id of ids) {
    const answer = review.answers.find((candidate) => candidate.id === id);
    if (answer !== undefined) {
      items.push({
        id,
        kind: 'answer',
        chip: answer.question ?? '·',
        text: answer.label,
      });
      continue;
    }
    const index = review.comments.findIndex(
      (comment) => comment.id === id || comment.replies.some((reply) => reply.id === id),
    );
    if (index < 0) {
      // C1 says every id names something in the read; if one doesn't (the read moved on), show it rather than drop it.
      items.push({ id, kind: 'comment', chip: '?', text: 'Not in this read any more' });
      continue;
    }
    const comment = review.comments[index];
    const reply = comment.replies.find((candidate) => candidate.id === id);
    const source = reply ?? comment;
    items.push({
      id,
      kind: 'comment',
      chip: String(index + 1),
      text: `${firstName(source.author)}: ${source.body}`,
    });
  }
  return items;
}
