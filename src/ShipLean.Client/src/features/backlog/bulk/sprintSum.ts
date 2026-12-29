import type { BacklogRowDto, BacklogSectionDto } from '@shiplean/core/api/views';
import type { VelocityDto } from '@shiplean/core/api/sprints';
import { formatTokens } from '@shiplean/core/tokens';

export interface SprintSum {
  /** The points the section holds now. */
  now: number;
  /** The points `rows` would add: rows already in the section add nothing, unestimated rows add 0. In tokens, theirs. */
  adding: number;
  after: number;
  /** The limit: the section's capacity, else the team's velocity (override first); null when neither exists. */
  of: number | null;
  over: boolean;
  /**
   * "13 + 8 = 21 / 22", without " / n" when there is no limit. In tokens what moves, "3 items · 180k" (empty when
   * nothing does): there is no capacity to hold it against. The one place a sprint's sum is formatted.
   */
  text: string;
}

const estimateOf = (row: BacklogRowDto) => row.tokens?.own ?? row.tokens?.childSum ?? null;

// The estimate of the rows together, null when none of them has one. A row here is a story, a bug or an action item, and
// never the parent of another.
function tokensOf(rows: readonly BacklogRowDto[]): number | null {
  const estimates = rows.map(estimateOf).filter((estimate) => estimate !== null);
  return estimates.length === 0 ? null : estimates.reduce((sum, estimate) => sum + estimate, 0);
}

// What the total leaves out, counted as the server counts it: what is missing under a row with no estimate of its own, or
// the row itself when there is nothing under it.
function missingIn({ tokens }: BacklogRowDto): number {
  if (tokens == null || tokens.own !== null) return 0;
  return tokens.childSum === null && tokens.unestimated === 0 ? 1 : tokens.unestimated;
}

/** What is being moved in a token project: "3 items · 180k", with "+1?" for what is missing, or "1 item · ?". */
export function movedText(rows: readonly BacklogRowDto[]): string {
  const items = `${rows.length} ${rows.length === 1 ? 'item' : 'items'}`;
  const total = tokensOf(rows);
  if (total === null) return `${items} · ?`;
  const missing = rows.reduce((sum, row) => sum + missingIn(row), 0);
  return `${items} · ${formatTokens(total)}${missing > 0 ? ` +${missing}?` : ''}`;
}

/** What a sprint section would hold after `rows` join it. */
export function sprintSum(
  section: BacklogSectionDto,
  rows: readonly BacklogRowDto[],
  velocity: VelocityDto | null,
): SprintSum {
  const moving = rows.filter((row) => (row.sprint?.id ?? null) !== (section.sprint?.id ?? null));
  if (section.tokens != null || rows.some((row) => row.tokens != null)) {
    const moved = tokensOf(moving) ?? 0;
    const text = moving.length === 0 ? '' : movedText(moving);
    return { now: 0, adding: moved, after: moved, of: null, over: false, text };
  }
  const adding = moving.reduce((sum, row) => sum + (row.points ?? 0), 0);
  const fromVelocity = velocity === null ? 0 : (velocity.override ?? velocity.average);
  const of = section.capacity ?? (fromVelocity > 0 ? fromVelocity : null);
  const now = section.points;
  const after = now + adding;
  return {
    now,
    adding,
    after,
    of,
    over: of !== null && after > of,
    text: `${now} + ${adding} = ${after}${of === null ? '' : ` / ${of}`}`,
  };
}
