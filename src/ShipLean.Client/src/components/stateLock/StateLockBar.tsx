import type { StateLockDto } from '@shiplean/core/api/workItems';
import { componentTestIds } from '../testIds';
import { stateLockBarSentence } from './stateLockText';

/**
 * The line across the top of a locked item's page. It offers the session when the screen says how to open one and the
 * agent has one.
 */
export function StateLockBar({
  lock,
  onOpenSession,
}: {
  lock: StateLockDto;
  onOpenSession?: () => void;
}) {
  return (
    <div
      data-testid={componentTestIds.stateLockBar}
      data-phase={lock.phase}
      className="state-lock-bar"
    >
      <span className="state-lock-ring" aria-hidden="true" />
      <div className="state-lock-bar-body">
        <span role="status" className="state-lock-bar-text">
          <b>{stateLockBarSentence(lock)}</b> The state is locked until it is done.
          <span className="state-lock-bar-rest"> You can still edit everything else.</span>
        </span>
        {onOpenSession && lock.sessionId ? (
          <button
            type="button"
            data-testid={componentTestIds.stateLockOpenSession}
            className="state-lock-open"
            onClick={onOpenSession}
          >
            Open the session
          </button>
        ) : null}
      </div>
    </div>
  );
}
