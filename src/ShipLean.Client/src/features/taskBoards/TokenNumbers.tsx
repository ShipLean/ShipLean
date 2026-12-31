import type { TokenTotalDto } from '@shiplean/core/api/estimates';
import { formatTokens } from '@shiplean/core/tokens';
import { EstimateTotal, nothingEstimated } from '../../components/estimate/EstimateTotal';

/** A token project's total and what is left of it, as the Feature board's header shows them. */
export function TokenNumbers({ tokens }: { tokens: TokenTotalDto }) {
  return (
    <span className="whitespace-nowrap">
      <EstimateTotal tokens={tokens} show="total" /> tokens
      {nothingEstimated(tokens) ? null : `, ${formatTokens(tokens.left)} left`}
    </span>
  );
}
