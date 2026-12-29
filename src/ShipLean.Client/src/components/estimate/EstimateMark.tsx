import type { TokenEstimateDto } from '@shiplean/core/api/estimates';
import type { WorkItemTypeId } from '@shiplean/core/api/refs';
import { formatTokens } from '@shiplean/core/tokens';
import { estimateTestIds as ids } from './testIds';

/** Above this a task is better split. */
const TASK_LIMIT = 100_000;

const full = (tokens: number) => tokens.toLocaleString('en-US');

const isLargeTask = (own: number, type: WorkItemTypeId) => type === 'task' && own > TASK_LIMIT;

function tooltip({ own, childSum, unestimated }: TokenEstimateDto, type: WorkItemTypeId) {
  if (own !== null) {
    const sum = childSum === null ? '' : `. Its children add up to ${full(childSum)}`;
    const split = isLargeTask(own, type) ? '. Over 100k: consider splitting it' : '';
    return `Own estimate: ${full(own)} tokens${sum}${split}`;
  }
  if (childSum === null) return 'Not estimated';
  const missing = unestimated > 0 ? `, plus ${unestimated} unestimated` : '';
  return `Sum of what is under it: ${full(childSum)} tokens${missing}`;
}

/** An item's estimate on a row or card: its own in bold, Σ for the sum of what is under it, ? for none. */
export function EstimateMark({ tokens, type }: { tokens: TokenEstimateDto; type: WorkItemTypeId }) {
  const { own, childSum, unestimated, sumOver } = tokens;
  return (
    <span
      data-testid={ids.mark}
      title={tooltip(tokens, type)}
      className="estimate-mark inline-flex items-baseline gap-1 whitespace-nowrap tabular-nums"
    >
      {own !== null ? (
        <span
          data-testid={ids.own}
          className={`font-semibold ${isLargeTask(own, type) ? 'text-caution' : ''}`}
        >
          {formatTokens(own)}
        </span>
      ) : null}
      {childSum !== null ? (
        <span
          data-testid={ids.sum}
          className={
            own !== null && sumOver ? 'font-semibold text-caution' : 'font-normal text-ink-muted'
          }
        >
          Σ{formatTokens(childSum)}
        </span>
      ) : null}
      {own === null && childSum !== null && unestimated > 0 ? (
        <span data-testid={ids.missing} className="font-semibold text-caution">
          +{unestimated}?
        </span>
      ) : null}
      {own === null && childSum === null ? (
        <span data-testid={ids.none} className="font-semibold text-caution">
          ?
        </span>
      ) : null}
    </span>
  );
}
