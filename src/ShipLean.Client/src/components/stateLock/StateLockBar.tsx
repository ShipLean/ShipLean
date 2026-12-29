import type { StateLockDto } from '@shiplean/core/api/workItems';
import { componentTestIds } from '../testIds';
import { stateLockHeadline } from './stateLockText';

/** The line across the top of a locked item's page. */
export function StateLockBar({ lock }: { lock: StateLockDto }) {
  return (
    <div
      role="status"
      data-testid={componentTestIds.stateLockBar}
      data-phase={lock.phase}
      className="state-lock-bar"
    >
      <span className="state-lock-ring" aria-hidden="true" />
      <span className="state-lock-bar-text">
        <b>
          {stateLockHeadline(lock)} since {lock.sinceLabel}.
        </b>{' '}
        The state is locked until it is done.
      </span>
    </div>
  );
}
