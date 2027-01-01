import type {
  AgentConnectionOption,
  ProjectDto,
  ProjectSettingsDto,
} from '@shiplean/core/api/projects';
import { FindingsPanel } from '../../findings/settings/FindingsPanel';
import { settingsTestIds } from '../testIds';
import { DesignPanel } from './DesignPanel';
import { EstimatesPanel } from './EstimatesPanel';
import { HolidaysPanel } from './HolidaysPanel';
import { FieldErrorText } from './FieldErrorText';
import { pickUnit } from './model';
import { Panel } from './Panel';
import { SeverityWeightsPanel } from './SeverityWeightsPanel';
import { SprintsSwitchPanel } from './SprintsSwitchPanel';
import type { TabProps } from './tabProps';
import { WorkingDays } from './WorkingDays';

const input =
  'h-7 w-full max-w-md rounded-control border border-edge bg-panel px-2 text-[length:var(--text-sm)] text-ink disabled:opacity-60 touch:min-h-[var(--touch-target)] touch:max-w-none';

export function GeneralTab({
  project,
  saved,
  agentConnections,
  ...tab
}: TabProps & {
  project: ProjectDto;
  saved: ProjectSettingsDto;
  agentConnections: AgentConnectionOption[];
}) {
  const { draft, setDraft, readOnly, errors } = tab;
  return (
    <>
      <Panel title="Project">
        <label className="grid gap-1 text-[length:var(--text-sm)] font-medium text-ink">
          Name
          <input
            id="settings-field-name"
            data-testid={settingsTestIds.generalName}
            className={input}
            value={draft.name}
            maxLength={80}
            disabled={readOnly}
            autoComplete="off"
            onChange={(e) => setDraft((d) => ({ ...d, name: e.target.value }))}
          />
          <FieldErrorText errors={errors} field="name" />
        </label>
        <label className="grid gap-1 text-[length:var(--text-sm)] font-medium text-ink">
          Description
          <textarea
            data-testid={settingsTestIds.generalDescription}
            className={`${input} h-16 max-w-lg py-1 touch:h-24`}
            value={draft.description}
            disabled={readOnly}
            onChange={(e) => setDraft((d) => ({ ...d, description: e.target.value }))}
          />
        </label>
        <div className="grid gap-1 text-[length:var(--text-sm)]">
          <span className="font-medium text-ink">Project key</span>
          <span
            data-testid={settingsTestIds.generalKey}
            title="The project key can't be changed"
            className="font-mono font-semibold text-ink"
          >
            {project.key} <span className="font-sans font-normal text-ink-muted">Read-only</span>
          </span>
          <span className="text-ink-muted">
            Set when the project was created and never changes, so {project.key}-123 keeps pointing
            at the same item.
          </span>
        </div>
        <div className="grid gap-1 text-[length:var(--text-sm)]">
          <span className="font-medium text-ink">Next item number</span>
          <span data-testid={settingsTestIds.generalNextNumber} className="font-mono text-ink">
            {project.key}-{project.nextItemNumber}
          </span>
        </div>
      </Panel>
      <SprintsSwitchPanel
        project={project}
        savedOn={saved.general.sprintsEnabled !== false}
        {...tab}
      />
      <EstimatesPanel
        unit={draft.estimateUnit}
        sprintsOn={draft.sprintsEnabled}
        readOnly={readOnly}
        onPick={(unit) => setDraft((d) => pickUnit(d, unit, saved.sprints))}
      />
      <Panel title="Agent">
        <label className="grid gap-1 text-[length:var(--text-sm)] font-medium text-ink">
          Agent connection
          <select
            data-testid={settingsTestIds.generalAgentConnection}
            className={input}
            value={draft.agentConnectionId}
            disabled={readOnly}
            onChange={(e) => setDraft((d) => ({ ...d, agentConnectionId: e.target.value }))}
          >
            <option value="">None</option>
            {agentConnections.map((c) => (
              <option key={c.id} value={c.id} disabled={c.archived}>
                {c.archived ? `${c.name} (archived)` : c.name}
              </option>
            ))}
          </select>
          <FieldErrorText errors={errors} field="agentConnectionId" />
          <span className="font-normal text-ink-muted">
            Where items sent to an agent go. An instance admin adds connections in Instance
            settings.
          </span>
        </label>
        <label className="grid gap-1 text-[length:var(--text-sm)] font-medium text-ink">
          Repository URL
          <input
            data-testid={settingsTestIds.generalRepoUrl}
            className={`${input} font-mono`}
            value={draft.repoUrl}
            placeholder="https://github.com/org/repo.git"
            spellCheck={false}
            autoComplete="off"
            disabled={readOnly}
            onChange={(e) => setDraft((d) => ({ ...d, repoUrl: e.target.value }))}
          />
          <FieldErrorText errors={errors} field="repoUrl" />
        </label>
        <label className="grid gap-1 text-[length:var(--text-sm)] font-medium text-ink">
          Base branch
          <input
            data-testid={settingsTestIds.generalRepoBaseBranch}
            className={`${input} font-mono`}
            value={draft.repoBaseBranch}
            placeholder="main"
            spellCheck={false}
            autoComplete="off"
            disabled={readOnly}
            onChange={(e) => setDraft((d) => ({ ...d, repoBaseBranch: e.target.value }))}
          />
          <FieldErrorText errors={errors} field="repoBaseBranch" />
        </label>
        <label className="grid gap-1 text-[length:var(--text-sm)] font-medium text-ink">
          UI source folders
          <textarea
            data-testid={settingsTestIds.generalUiSourceFolders}
            className={`${input} h-16 py-1 font-mono touch:h-24`}
            value={draft.uiSourceFolders}
            placeholder="web/src"
            spellCheck={false}
            autoComplete="off"
            disabled={readOnly}
            onChange={(e) => setDraft((d) => ({ ...d, uiSourceFolders: e.target.value }))}
          />
          <span className="font-normal text-ink-muted">
            One folder per line, from the repository root. A planned task that names a file in one
            of them needs a mock-up.
          </span>
        </label>
      </Panel>
      <Panel title="Working days">
        <WorkingDays {...tab} />
      </Panel>
      <HolidaysPanel {...tab} />
      <SeverityWeightsPanel {...tab} />
      <DesignPanel
        projectKey={project.key}
        agent={
          agentConnections.find((c) => c.id === tab.draft.agentConnectionId && !c.archived)?.name
        }
        {...tab}
      />
      <FindingsPanel projectKey={project.key} savedName={saved.general.findingsAppName} {...tab} />
      <Panel title="Meetings" badge="Admins only" testId={settingsTestIds.meetingsPanel}>
        <div className="grid gap-1 text-[length:var(--text-sm)]">
          <label className="flex items-center gap-2 font-medium text-ink">
            <input
              type="checkbox"
              data-testid={settingsTestIds.meetingsEnabled}
              className="touch:size-[var(--touch-target)]"
              checked={draft.meetingsEnabled}
              disabled={readOnly}
              onChange={(e) => setDraft((d) => ({ ...d, meetingsEnabled: e.target.checked }))}
            />
            Keep meeting transcripts and summaries in {project.key}
          </label>
          <span className="max-w-xl text-ink-muted">
            Adds Meetings to the navigation and turns on the meeting tools for agents (
            <code className="font-mono">add_meeting</code>,{' '}
            <code className="font-mono">get_meeting</code>,{' '}
            <code className="font-mono">list_meetings</code>,{' '}
            <code className="font-mono">update_meeting</code>). Meetings are visible to every
            project member. Turning this off hides them and makes the tools refuse; it never deletes
            a meeting, and turning it on again brings them all back.
          </span>
        </div>
      </Panel>
    </>
  );
}
