import type { TokenTotalDto } from '@shiplean/core/api/estimates';
import { formatTokens } from '@shiplean/core/tokens';
import { estimateTestIds as ids } from './testIds';

/** The estimate of a group of items, in a header or footer: what it adds up to, or what is left of it. */
export function EstimateTotal({ tokens, show }: { tokens: TokenTotalDto; show: 'total' | 'left' }) {
  const value = show === 'total' ? tokens.total : tokens.left;
  const { unestimated } = tokens;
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
