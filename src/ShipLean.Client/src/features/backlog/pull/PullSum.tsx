import { EstimateTotal } from '../../../components/estimate/EstimateTotal';
import { backlogTestIds as ids } from '../testIds';
import type { PullLine } from './usePullLine';

/** What the sprint holds once the line is pulled, on the desktop and at touch. */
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
