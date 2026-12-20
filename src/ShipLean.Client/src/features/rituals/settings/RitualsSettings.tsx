import { Link } from 'react-router-dom';
import type { ProjectDto, ProjectGeneralSettings } from '@shiplean/core/api/projects';
import { routePath } from '../../../routes';
import { FieldErrorText } from '../../settings/draft/FieldErrorText';
import { Panel } from '../../settings/draft/Panel';
import type { TabProps } from '../../settings/draft/tabProps';
import { useRituals } from '../ritualQueries';
import { ritualsTestIds } from '../testIds';

const button =
  'inline-flex h-7 shrink-0 items-center rounded-control border border-edge bg-panel px-3 text-[length:var(--text-sm)] font-medium text-ink hover:bg-signal-soft focus-visible:outline-2 focus-visible:outline-signal touch:min-h-[var(--touch-target)]';

// How many rituals are on and when the next one runs, from the list. Read only while the saved settings have Rituals on:
// the API refuses the list while it is off. An ISO time in UTC sorts as text, so the earliest is the smallest.
function RitualsOn({ projectId }: { projectId: string }) {
  const rituals = useRituals(projectId).data?.rituals;
  if (rituals === undefined) return null;
  const on = rituals.filter((r) => r.enabled);
  const next = on
    .filter((r) => r.nextDueAt !== null && r.nextDueLabel !== null)
    .sort((a, b) => (a.nextDueAt ?? '').localeCompare(b.nextDueAt ?? ''))[0];
  return (
    <>
      {' '}
      <b className="font-semibold text-ink">
        {on.length} {on.length === 1 ? 'ritual' : 'rituals'} on
      </b>
      {next === undefined ? '.' : `, next run ${next.nextDueLabel}.`}
    </>
  );
}

// Project settings › Rituals (design/screens/ritual-settings.light.png). The switch edits the settings draft and is saved by
// the frame's Save, like the Design panel's. The connection that counts is the saved one: `saved` is the settings as the
// server last sent them.
export function RitualsSettings({
  project,
  saved,
  draft,
  setDraft,
  readOnly,
  errors,
}: TabProps & { project: ProjectDto; saved: ProjectGeneralSettings }) {
  const connection = saved.agentConnections.find(
    (c) => c.id === saved.agentConnectionId && !c.archived,
  );
  const unsavedChoice = draft.agentConnectionId !== (saved.agentConnectionId ?? '');
  // Without a live connection the box can't be ticked, but one that is already on can still be unticked.
  const locked = readOnly || (connection === undefined && !draft.ritualsEnabled);
  return (
    <Panel title="Rituals" badge="Admins only" testId={ritualsTestIds.settingsPanel}>
      <div className="grid justify-items-start gap-[9px] text-[length:var(--text-sm)] touch:gap-1.5">
        <label
          className={`flex items-start gap-2 text-[length:var(--text-base)] font-semibold touch:items-center touch:text-[length:var(--text-sm)] touch:font-medium ${locked ? 'text-ink-muted' : 'text-ink'}`}
        >
          <input
            type="checkbox"
            id="settings-field-ritualsEnabled"
            data-testid={ritualsTestIds.settingsEnabled}
            className="mt-[3px] touch:mt-0 touch:size-[var(--touch-target)]"
            checked={draft.ritualsEnabled}
            disabled={locked}
            onChange={(e) => setDraft((d) => ({ ...d, ritualsEnabled: e.target.checked }))}
          />
          Run prompts on a schedule in {project.key}
        </label>
        <span className="max-w-[68ch] touch:max-w-xl text-ink-muted">
          Adds Rituals to the side menu. Admins write prompts and choose when an agent runs them.
          Off for every project until an admin turns it on. Turning it off stops new runs and
          deletes nothing.
        </span>
        {connection === undefined ? null : (
          <span className="max-w-[68ch] touch:max-w-xl text-ink-muted">
            Agent: <b className="font-semibold text-ink">{connection.name}</b>, connected.
            {saved.ritualsEnabled ? <RitualsOn projectId={project.id} /> : null}
          </span>
        )}
        {connection !== undefined && unsavedChoice ? (
          <span className="max-w-[68ch] touch:max-w-xl text-ink-muted">
            The connection chosen in General is not saved yet. Rituals uses {connection.name} until
            you save it.
          </span>
        ) : null}
        <FieldErrorText errors={errors} field="ritualsEnabled" />
        {connection === undefined ? (
          <div
            data-testid={ritualsTestIds.settingsNoConnection}
            className="flex w-full flex-wrap items-center justify-between gap-3 rounded-control border border-l-[3px] border-edge border-l-caution px-3 py-[9px] text-ink touch:border-l-4 touch:py-2"
          >
            <span>
              {unsavedChoice && draft.agentConnectionId !== ''
                ? 'Save the connection you chose in General first, then turn Rituals on.'
                : 'This project has no agent connection. Choose one in the project’s General settings.'}
            </span>
            <Link
              data-testid={ritualsTestIds.settingsGoToGeneral}
              to={routePath('projectSettings', { key: project.key, tab: 'general' })}
              className={button}
            >
              Go to General
            </Link>
          </div>
        ) : null}
      </div>
    </Panel>
  );
}
