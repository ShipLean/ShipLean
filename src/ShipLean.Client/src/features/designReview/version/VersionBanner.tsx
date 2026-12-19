import { designReviewTestIds as ids } from '../testIds';

const plural = (n: number, one: string, many: string) => `${String(n)} ${n === 1 ? one : many}`;

// The green strip under the panel header (design-review.html `.ver`): a new version waits, or has just arrived.
export function VersionBanner({
  kind,
  version,
  onShow,
  onDismiss,
  who,
  resolved,
  outdated,
}: {
  kind: 'waiting' | 'here';
  version: number;
  onShow?: () => void;
  onDismiss?: () => void;
  who: string | null;
  resolved: number;
  outdated: number;
}) {
  const parts: string[] = [];
  if (resolved > 0)
    parts.push(`${who ?? 'The agent'} resolved ${plural(resolved, 'comment', 'comments')}.`);
  if (outdated > 0)
    parts.push(`${plural(outdated, 'comment is', 'comments are')} about text that’s gone.`);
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
          <p className="col-start-2 m-0">It will show when you post or cancel your comment.</p>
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
