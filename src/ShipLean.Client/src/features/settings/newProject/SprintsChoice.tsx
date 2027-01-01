import { settingsTestIds as ids } from '../testIds';
import type { FormProps } from './formProps';

/** Whether the new project plans in sprints, in the words of the settings switch. */
export function SprintsChoice({ form, patch }: FormProps) {
  return (
    <div className="grid gap-1 text-[length:var(--text-sm)]">
      <label className="flex items-center gap-2 font-medium text-ink">
        <input
          type="checkbox"
          data-testid={ids.newProjectSprintsEnabled}
          className="touch:size-[var(--touch-target)]"
          checked={form.sprintsEnabled}
          onChange={(e) => patch({ sprintsEnabled: e.target.checked })}
        />
        Plan in sprints
      </label>
      <span className="max-w-xl text-ink-muted">
        {form.sprintsEnabled
          ? 'Adds sprint planning, the sprint Taskboard, capacity, velocity and the forecast.'
          : 'The project will work without sprints. Tasks move on each Feature’s task board, and Inspection counts by week. You can turn sprints on later in Settings.'}
      </span>
    </div>
  );
}
