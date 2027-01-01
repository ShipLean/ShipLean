import { settingsTestIds as ids } from '../testIds';
import type { FormProps } from './formProps';

export function FirstSprintFields({ form, patch }: FormProps) {
  return (
    <>
      <label className="flex items-center gap-2 text-[length:var(--text-sm)] text-ink">
        <input
          type="checkbox"
          data-testid={ids.newProjectSprintToggle}
          checked={form.sprint}
          onChange={(e) => patch({ sprint: e.target.checked })}
        />
        Create the first sprint
      </label>
      {form.sprint ? (
        <div className="flex items-center gap-2 text-[length:var(--text-sm)] text-ink-muted touch:grid touch:grid-cols-[auto_max-content] touch:justify-start">
          <label htmlFor="settings-newproject-start">Starts</label>
          <input
            id="settings-newproject-start"
            type="date"
            data-testid={ids.newProjectSprintStart}
            className="h-7 rounded-control border border-edge bg-panel px-2 text-[length:var(--text-sm)] text-ink"
            value={form.start}
            onChange={(e) => patch({ datesEdited: true, start: e.target.value, end: form.end })}
          />
          <label htmlFor="settings-newproject-end">Ends</label>
          <input
            id="settings-newproject-end"
            type="date"
            data-testid={ids.newProjectSprintEnd}
            className="h-7 rounded-control border border-edge bg-panel px-2 text-[length:var(--text-sm)] text-ink"
            value={form.end}
            onChange={(e) => patch({ datesEdited: true, start: form.start, end: e.target.value })}
          />
        </div>
      ) : (
        <span className="text-[length:var(--text-sm)] text-ink-muted">
          The backlog works without sprints. Create one from Sprints when you are ready.
        </span>
      )}
    </>
  );
}
