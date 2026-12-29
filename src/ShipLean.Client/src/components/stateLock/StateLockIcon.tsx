import type { StateLockDto } from '@shiplean/core/api/workItems';
import { componentTestIds } from '../testIds';
import './stateLock.css';

/**
 * The small padlock beside a key or a state. It is decoration: the chip and the bar say it in words. `lock` is left out
 * where only the fact of the lock is known.
 */
export function StateLockIcon({ lock }: { lock?: StateLockDto }) {
  return (
    <svg
      data-testid={componentTestIds.stateLockIcon}
      data-phase={lock?.phase}
      className="state-lock-icon"
      width="11"
      height="12"
      viewBox="0 0 11 12"
      fill="none"
      aria-hidden="true"
    >
      <rect x="1" y="5" width="9" height="6.2" rx="1.4" fill="currentColor" />
      <path d="M3 5V3.4a2.5 2.5 0 0 1 5 0V5" stroke="currentColor" strokeWidth="1.5" />
    </svg>
  );
}
