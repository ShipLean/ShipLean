const plural = (n: number, one: string, many: string) => `${String(n)} ${n === 1 ? one : many}`;

/**
 * The sentence under "vN is here" (design-review.html line 88). `outdated` holds the comments the new version has no part for
 * that are in this read; `outdatedCount` is how many the frame reported, so a comment that is not in the read gets the count form.
 */
export function arrivedLine(
  agent: string,
  resolved: number,
  questions: number,
  outdated: readonly { name: string; newer: boolean }[],
  outdatedCount: number,
): string {
  const parts: string[] = [];
  const asked = `has a question on ${String(questions)}`;
  if (resolved > 0)
    parts.push(
      `${agent} resolved ${plural(resolved, 'comment', 'comments')}${questions > 0 ? ` and ${asked}` : ''}.`,
    );
  else if (questions > 0) parts.push(`${agent} ${asked}.`);
  const [only] = outdated;
  if (outdatedCount === 1 && outdated.length === 1 && only !== undefined)
    parts.push(`${only.name}’s ${only.newer ? 'newer ' : ''}comment is about text that’s gone.`);
  else if (outdatedCount > 0)
    parts.push(`${plural(outdatedCount, 'comment is', 'comments are')} about text that’s gone.`);
  return parts.join(' ');
}
