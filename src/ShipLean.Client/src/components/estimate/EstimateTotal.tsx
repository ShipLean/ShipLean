import type { TokenTotalDto } from '@shiplean/core/api/estimates';
import { formatTokens } from '@shiplean/core/tokens';
import { estimateTestIds as ids } from './testIds';

/** True when no item of the group has an estimate, which is not the same as 0. */
export const nothingEstimated = ({ total, unestimated }: TokenTotalDto) =>
  total === 0 && unestimated > 0;

/** The estimate of a group of items, in a header or footer: what it adds up to, or what is left of it. ? when nothing is estimated. */
export function EstimateTotal({ tokens, show }: { tokens: TokenTotalDto; show: 'total' | 'left' }) {
  const value = show === 'total' ? tokens.total : tokens.left;
  const { unestimated } = tokens;
  if (nothingEstimated(tokens)) {
    return (
      <span
        data-testid={ids.total}
        title={`Not estimated: ${unestimated} ${unestimated === 1 ? 'item' : 'items'}`}
        className="font-semibold text-caution"
      >
        ?
      </span>
    );
  }
  const missing = unestimated > 0 ? `, plus ${unestimated} unestimated` : '';
  return (
    <span
      data-testid={ids.total}
      title={`${value.toLocaleString('en-US')} tokens${missing}`}
      className="whitespace-nowrap tabular-nums"
    >
      {formatTokens(value)}
      {unestimated > 0 ? (
        <>
          {' '}
          <span data-testid={ids.totalMissing} className="font-semibold text-caution">
            +{unestimated}?
          </span>
        </>
      ) : null}
    </span>
  );
}
