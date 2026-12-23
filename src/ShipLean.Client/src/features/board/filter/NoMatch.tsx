import type { Level } from '../../../routes';
import { boardTestIds as ids } from '../testIds';

const WHAT: Record<Level, string> = {
  epics: 'Epic',
  features: 'Feature',
  stories: 'card',
};

// Under the columns while a filter is on and no card is visible.
export function NoMatch({ level, onClear }: { level: Level; onClear: () => void }) {
  return (
    <div
      data-testid={ids.noMatch}
      role="status"
      className="flex flex-wrap items-center justify-center gap-2 p-5 text-ink-muted"
    >
      <span>No {WHAT[level]} matches this filter.</span>
      <button
        type="button"
        data-testid={ids.noMatchClear}
        className="btn-ghost touch:min-h-(--touch-target)"
        onClick={onClear}
      >
        Clear filter
      </button>
    </div>
  );
}
