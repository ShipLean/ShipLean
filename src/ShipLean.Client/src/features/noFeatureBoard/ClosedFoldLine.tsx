import { noFeatureBoardTestIds as ids } from './testIds';

/** The one line the closed stories and bugs are folded behind. */
export function ClosedFoldLine({
  count,
  open,
  onToggle,
}: {
  count: number;
  open: boolean;
  onToggle: () => void;
}) {
  return (
    <button
      type="button"
      data-testid={ids.closedFold}
      aria-expanded={open}
      className="btn-ghost justify-self-start touch:h-[var(--touch-target)]"
      onClick={onToggle}
    >
      {open ? 'Hide' : 'Show'} {count} closed {count === 1 ? 'story or bug' : 'stories and bugs'}
    </button>
  );
}
