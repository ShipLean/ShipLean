import type { ProjectDto } from '@shiplean/core/api/projects';
import { settingsTestIds } from '../testIds';
import { Panel } from './Panel';
import { SprintStop } from './SprintStop';
import type { TabProps } from './tabProps';

/** The project's sprints switch. Unticking it while a sprint has to be closed first stops here. */
export function SprintsSwitchPanel({
  project,
  savedOn,
  draft,
  setDraft,
  readOnly,
}: TabProps & { project: ProjectDto; savedOn: boolean }) {
  return (
    <>
      <Panel title="Sprints" badge="Admins only" testId={settingsTestIds.sprintsSwitchPanel}>
        <div className="grid gap-1 text-[length:var(--text-sm)]">
          <label className="flex items-center gap-2 font-medium text-ink">
            <input
              type="checkbox"
              data-testid={settingsTestIds.sprintsEnabled}
              className="touch:size-[var(--touch-target)]"
              checked={draft.sprintsEnabled}
              disabled={readOnly}
              onChange={(e) => setDraft((d) => ({ ...d, sprintsEnabled: e.target.checked }))}
            />
            Plan {project.key} in sprints
          </label>
          <span className="max-w-xl text-ink-muted">
            {draft.sprintsEnabled
              ? 'Adds sprint planning, the sprint Taskboard, capacity, velocity and the forecast. Turning this off hides them and never deletes a sprint.'
              : `${project.key} will work without sprints. Tasks move on each Feature’s task board, and Inspection counts by week. Sprints are hidden, not deleted. Tick this again to bring them back.`}
          </span>
        </div>
      </Panel>
      {savedOn && !readOnly ? (
        <SprintStop
          project={project}
          unticked={!draft.sprintsEnabled}
          onCancel={() => setDraft((d) => ({ ...d, sprintsEnabled: true }))}
        />
      ) : null}
    </>
  );
}
