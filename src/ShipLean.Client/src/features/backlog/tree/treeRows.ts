import type { TokenEstimateDto } from '@shiplean/core/api/estimates';
import type { BacklogRowDto } from '@shiplean/core/api/views';
import { isStoryLevel } from '@shiplean/core/api/workItemTypes';
import { formatTokens } from '@shiplean/core/tokens';

/** The rows shown: everything under a collapsed row (the rows deeper than it, up to the next row as shallow) is hidden. */
export function visibleRows(
  rows: readonly BacklogRowDto[],
  collapsed: ReadonlySet<string>,
): BacklogRowDto[] {
  const shown: BacklogRowDto[] = [];
  let hiddenBelow: number | null = null;
  for (const row of rows) {
    if (hiddenBelow !== null) {
      if (row.depth > hiddenBelow) continue;
      hiddenBelow = null;
    }
    shown.push(row);
    if (collapsed.has(row.id)) hiddenBelow = row.depth;
  }
  return shown;
}

// A group's estimate as text, as EstimateMark says it: its own, then Σ for the sum, +n? when only a sum shows.
function estimateText({ own, childSum, unestimated }: TokenEstimateDto) {
  const parts: string[] = [];
  if (own !== null) parts.push(formatTokens(own));
  if (childSum !== null) {
    const missing = own === null && unestimated > 0 ? ` +${unestimated}?` : '';
    parts.push(`Σ${formatTokens(childSum)}${missing}`);
  }
  return parts;
}

/**
 * "N items · Σ P pts": the stories and bugs under a group (closed ones only when Completed is on) and the points under
 * them, open and closed (the Features backlog and board sum the same way). In a token project the estimate takes the
 * points' place.
 */
export function rollupText(row: BacklogRowDto, includeCompleted: boolean): string {
  const count = row.rollups
    .filter((r) => isStoryLevel(r.type))
    .reduce((sum, r) => sum + r.open + (includeCompleted ? r.closed : 0), 0);
  const items = `${count} ${count === 1 ? 'item' : 'items'}`;
  if (row.tokens != null) return [items, ...estimateText(row.tokens)].join(' · ');
  return row.childPoints === null ? items : `${items} · Σ ${row.childPoints} pts`;
}
