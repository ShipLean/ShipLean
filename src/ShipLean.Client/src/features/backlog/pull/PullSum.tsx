import { EstimateTotal } from '../../../components/estimate/EstimateTotal';
import { backlogTestIds as ids } from '../testIds';
import type { PullLine } from './usePullLine';

/** The pull line's total, desktop and touch: in points, what the sprint holds once pulled; in tokens, what the line takes. */
export function PullSum({ line }: { line: PullLine }) {
  const over = line.sum?.over ?? false;
  return (
    <span
      data-testid={ids.pullSum}
      data-over={over}
      className={over ? 'font-semibold text-alert' : 'font-semibold'}
    >
      {line.tokenTotal === null ? null : (
        <>
          <EstimateTotal tokens={line.tokenTotal} show="total" />{' '}
        </>
      )}
      {line.sumText}
    </span>
  );
}
