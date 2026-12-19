import { designReviewTestIds as ids } from '../testIds';

const plural = (n: number, one: string, many: string) => `${String(n)} ${n === 1 ? one : many}`;

// The green strip under the panel header (design-review.html `.ver`): a new version waits, or has just arrived.
export function VersionBanner({
  kind,
  version,
  onShow,
  onDismiss,
  holdBy = 'comment',
  agent = 'The agent',
  resolved = 0,
  questions = 0,
  outdated = [],
  outdatedCount = 0,
}: {
  kind: 'waiting' | 'here';
  version: number;
  onShow?: () => void;
  onDismiss?: () => void;
  /** What holds the swap: a comment being written, or an answer waiting for Confirm. */
  holdBy?: 'comment' | 'answer';
  /** The agent's name: who resolved, or who asked. */
  agent?: string;
  resolved?: number;
  questions?: number;
  /** The comments the new version has no part for that are in this read; `outdatedCount` is how many the frame reported. */
  outdated?: { name: string; newer: boolean }[];
  outdatedCount?: number;
}) {
  const parts: string[] = [];
  const asked = `has a question on ${String(questions)}`;
  if (resolved > 0)
    parts.push(
      `${agent} resolved ${plural(resolved, 'comment', 'comments')}${questions > 0 ? ` and ${asked}` : ''}.`,
    );
  else if (questions > 0) parts.push(`${agent} ${asked}.`);
  const [only] = outdated;
  if (outdatedCount === 1 && outdated.length === 1 && only !== undefined)
    parts.push(`${only.name}’s ${only.newer ? 'newer ' : ''}comment is about text that’s gone.`);
  else if (outdatedCount > 0)
    parts.push(`${plural(outdatedCount, 'comment is', 'comments are')} about text that’s gone.`);
  return (
    <div
      data-testid={ids.versionBanner}
      className="grid grid-cols-[20px_minmax(0,1fr)] gap-x-2 gap-y-[3px] border-b border-edge bg-[color-mix(in_srgb,var(--color-ok)_11%,var(--color-surface))] px-3 py-2.5 text-[length:var(--text-sm)]"
    >
      <span
        aria-hidden="true"
        className="inline-grid size-[15px] place-items-center self-center justify-self-center rounded-full bg-[var(--color-ok)] text-[9px] leading-none font-bold text-[var(--color-surface)]"
      >
        ✓
      </span>
      <b className="leading-5">
        {kind === 'waiting' ? `v${String(version)} is ready` : `v${String(version)} is here`}
      </b>
      {kind === 'waiting' ? (
        <>
          <p className="col-start-2 m-0">
            {holdBy === 'answer'
              ? 'It will show when you confirm or clear your answer.'
              : 'It will show when you post or cancel your comment.'}
          </p>
          <p className="col-start-2 m-0">
            <button
              type="button"
              data-testid={ids.versionSwap}
              className="btn h-[22px] px-[7px] text-[length:var(--text-xs)] touch:h-8 touch:px-2.5 touch:text-[length:var(--text-sm)]"
              onClick={onShow}
            >
              Show v{version} now
            </button>
          </p>
        </>
      ) : (
        <>
          {parts.length > 0 && <p className="col-start-2 m-0">{parts.join(' ')}</p>}
          <p className="col-start-2 m-0">
            <button
              type="button"
              data-testid={ids.versionDismiss}
              className="btn h-[22px] px-[7px] text-[length:var(--text-xs)] touch:h-8 touch:px-2.5 touch:text-[length:var(--text-sm)]"
              onClick={onDismiss}
            >
              Dismiss
            </button>
          </p>
        </>
      )}
    </div>
  );
}
