import type { FunctionComponent } from 'react';
import { meetingsEditTestIds as ids } from '../editTestIds';

export interface SummaryModeToggleProps {
  editing: boolean;
  onChange: (editing: boolean) => void;
}

const side =
  'cursor-pointer px-2.5 text-[length:var(--text-xs)] text-ink-muted aria-pressed:bg-signal-soft aria-pressed:font-semibold aria-pressed:text-ink touch:min-h-(--touch-target) touch:px-3 touch:text-[length:var(--text-sm)]';

// The Summary header's View | Edit toggle (design/screens/meeting.html). Edit opens the text editor in place of the text;
// View closes it without saving.
export const SummaryModeToggle: FunctionComponent<SummaryModeToggleProps> = ({
  editing,
  onChange,
}) => (
  <div
    role="group"
    aria-label="Summary mode"
    className="inline-flex h-6 overflow-hidden rounded-control border border-edge bg-panel touch:h-auto"
  >
    <button
      type="button"
      data-testid={ids.summaryView}
      aria-pressed={!editing}
      className={side}
      onClick={() => onChange(false)}
    >
      View
    </button>
    <button
      type="button"
      data-testid={ids.summaryEdit}
      aria-pressed={editing}
      className={`${side} border-l border-edge`}
      onClick={() => onChange(true)}
    >
      Edit
    </button>
  </div>
);
