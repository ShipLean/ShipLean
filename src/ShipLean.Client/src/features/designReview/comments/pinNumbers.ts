// A comment's number on the design and on its card: its place in the review's comments (oldest first, resolved included) plus one.
// A resolved comment keeps its number, so resolving one never renumbers the others.
export function pinNumber(comments: readonly { id: string }[], id: string): number {
  return comments.findIndex((comment) => comment.id === id) + 1;
}
