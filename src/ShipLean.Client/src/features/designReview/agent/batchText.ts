export const plural = (count: number, one: string, many: string) =>
  `${String(count)} ${count === 1 ? one : many}`;

/** "1 answer and 3 comments", or "only your message" when there is neither. */
export function batchSummary(answers: number, comments: number, none = 'only your message') {
  return (
    [
      answers > 0 && plural(answers, 'answer', 'answers'),
      comments > 0 && plural(comments, 'comment', 'comments'),
    ]
      .filter((part) => part !== false)
      .join(' and ') || none
  );
}
