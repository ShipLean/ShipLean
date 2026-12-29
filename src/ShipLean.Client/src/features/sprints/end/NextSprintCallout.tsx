import type { TokenTotalDto } from '@shiplean/core/api/estimates';
import type { SprintRef } from '@shiplean/core/api/refs';
import { EstimateTotal } from '../../../components/estimate/EstimateTotal';
import { sprintsTestIds as ids } from '../testIds';
import type { NextSprintFigures } from './rolloverChoices';

/** The next sprint's total against its team capacity after this move: a warning when over, never a block. */
export function NextSprintCallout({
  sprint,
  figures,
}: {
  sprint: SprintRef;
  figures: NextSprintFigures;
}) {
  const over = figures.over > 0;
  return (
    <div
      data-testid={ids.endAfter}
      data-over={over}
      role={over ? 'alert' : undefined}
      className={`rounded-panel border border-edge border-l-[3px] bg-sunken px-3 py-2 text-[length:var(--text-sm)] ${
        over ? 'border-l-caution' : 'border-l-edge'
      }`}
    >
      {figures.capacity === null ? (
        <>
          <b className="block">{`${sprint.name} after this: ${figures.total} pts`}</b>
          No capacity is entered for it yet.
        </>
      ) : (
        <>
          <b className="block">{`${sprint.name} after this: ${figures.total} / ${figures.capacity} pts`}</b>
          {over
            ? `${figures.over} over team capacity. A warning only; nothing is blocked.`
            : `${figures.room} pts of room left.`}
        </>
      )}
    </div>
  );
}

/**
 * The same in a project that estimates in tokens: what the server says is already planned into the next sprint. There is
 * no capacity to be over.
 */
export function TokenNextSprintCallout({
  sprint,
  tokens,
}: {
  sprint: SprintRef;
  tokens: TokenTotalDto;
}) {
  return (
    <div
      data-testid={ids.endAfter}
      data-over={false}
      className="rounded-panel border border-edge border-l-[3px] border-l-edge bg-sunken px-3 py-2 text-[length:var(--text-sm)]"
    >
      <b className="block">
        {`${sprint.name}: `}
        <EstimateTotal tokens={tokens} show="total" />
        {' tokens planned'}
      </b>
    </div>
  );
}
