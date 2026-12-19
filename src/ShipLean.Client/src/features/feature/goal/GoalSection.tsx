import { useState } from 'react';
import { useTouchShell } from '../../../touch/useTouchShell';
import { textareaClass } from '../../workItem/form/inputClasses';
import type { FeatureRegionProps } from '../FeatureRegionProps';
import { featureTestIds as ids } from '../testIds';

// The Feature's goal, one or two sentences above the description. It edits the form's draft; Save sends it. On desktop
// the text reads at 14px with room to breathe (the mock-up's `.goal p`); touch keeps body size. It sits in a panel of its
// own, with the same edges and text inset as the Decisions and questions panel under it (1px edge + 15px padding).
export function GoalSection({ draft, changed, setField, saveError }: FeatureRegionProps) {
  const [editing, setEditing] = useState(false);
  const { touch } = useTouchShell();
  const error = saveError?.field === 'goal' ? saveError.message : null;
  return (
    <section
      data-testid={ids.goal}
      aria-label="Goal"
      className="-ml-4 grid grid-cols-[minmax(0,1fr)] gap-1 rounded-panel border border-edge bg-panel py-3 pr-4 pl-[15px] touch:ml-0 touch:px-3"
    >
      <header className="flex items-center gap-2">
        <h2 className="text-[length:var(--text-xs)] font-semibold tracking-wide text-ink-muted uppercase">
          Goal
        </h2>
        {changed.includes('goal') ? (
          <span
            role="img"
            aria-label="Unsaved change"
            className="size-1.5 rounded-full bg-signal"
          />
        ) : null}
        {editing || error ? null : (
          <button
            type="button"
            data-testid={ids.goalEdit}
            className="ml-auto h-6 rounded-control px-2 text-[length:var(--text-xs)] text-signal hover:bg-signal-soft touch:h-8 touch:min-w-[var(--touch-target)]"
            onClick={() => setEditing(true)}
          >
            Edit
          </button>
        )}
      </header>
      {editing || error ? (
        <textarea
          data-testid={ids.goalInput}
          aria-label="Goal"
          aria-invalid={error !== null}
          rows={2}
          className={`${textareaClass} min-h-0 font-[family-name:var(--font-sans)] touch:min-h-20 touch:w-full`}
          value={draft.goal}
          onChange={(event) => setField({ goal: event.target.value })}
        />
      ) : (
        <p
          data-testid={ids.goalView}
          className={
            touch
              ? 'm-0 text-[length:var(--text-base)] break-words text-ink'
              : 'm-0 max-w-[780px] text-[length:var(--text-md)] leading-[1.5] break-words text-ink'
          }
        >
          {draft.goal === '' ? (
            <span className="text-ink-muted">No goal yet. Edit to add one.</span>
          ) : (
            draft.goal
          )}
        </p>
      )}
      {error ? (
        <p
          role="alert"
          data-testid={ids.goalError}
          className="m-0 text-[length:var(--text-sm)] text-alert"
        >
          {error}
        </p>
      ) : null}
    </section>
  );
}
