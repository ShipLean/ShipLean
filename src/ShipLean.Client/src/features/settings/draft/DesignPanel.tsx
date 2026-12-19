import { settingsTestIds } from '../testIds';
import { designReviewTestIds } from '../../designReview/testIds';
import { FieldErrorText } from './FieldErrorText';
import { Panel } from './Panel';
import type { TabProps } from './tabProps';

export function DesignPanel({
  projectKey,
  draft,
  setDraft,
  readOnly,
  errors,
  agent,
}: Pick<TabProps, 'draft' | 'setDraft' | 'readOnly' | 'errors'> & {
  projectKey: string;
  /** The name of the project's live agent connection, when it has one. */
  agent?: string;
}) {
  return (
    <Panel title="Design" badge="Admins only" testId={settingsTestIds.designPanel}>
      <div className="grid grid-cols-[180px_minmax(0,1fr)] text-[length:var(--text-sm)] touch:grid-cols-1">
        <div className="pr-3 font-medium text-ink-muted touch:pb-0">Design</div>
        <div className="grid justify-items-start gap-1.5 touch:pt-1.5">
          <label className="flex items-center gap-2 font-medium text-ink">
            <input
              type="checkbox"
              data-testid={settingsTestIds.designEnabled}
              className="touch:size-[var(--touch-target)]"
              checked={draft.designEnabled}
              disabled={readOnly}
              onChange={(e) => setDraft((d) => ({ ...d, designEnabled: e.target.checked }))}
            />
            Show the design system in {projectKey}
          </label>
          <span className="max-w-xl text-ink-muted">
            Adds Design to the navigation after Boards: the tier and checks of the repository’s
            design system, its colours, logo and type, and the screen mock-ups on Features. Turns on{' '}
            <code className="font-mono">design_system</code> and{' '}
            <code className="font-mono">design_mockups</code> for agents. Off for a new project.
            Turning it off hides them and deletes nothing: mock-ups stay on their Features.
          </span>
        </div>
        <div className="pr-3 pt-3 font-medium text-ink-muted touch:pt-3">Design review</div>
        <div className="grid justify-items-start gap-1.5 pt-3 touch:pt-1.5">
          <label className="flex items-center gap-2 font-medium text-ink">
            <input
              type="checkbox"
              data-testid={designReviewTestIds.settingsSwitch}
              className="touch:size-[var(--touch-target)]"
              checked={draft.designReviewEnabled}
              disabled={readOnly || !draft.designEnabled}
              onChange={(e) => setDraft((d) => ({ ...d, designReviewEnabled: e.target.checked }))}
            />
            Let people review designs in {projectKey}
          </label>
          <span className="max-w-xl text-ink-muted">
            An HTML page on a Feature can be marked as a design to review. People comment on it and
            answer its choices. With an agent connected, they can send those to it. Off for every
            project until an admin turns it on. It needs Design to be on. Turning it off hides the
            comments and keeps them.
          </span>
          {agent ? (
            <span
              data-testid={designReviewTestIds.settingsAgentLine}
              className="max-w-xl text-ink-muted"
            >
              Agent: <b className="font-semibold text-ink">{agent}</b>, connected.
            </span>
          ) : null}
          {draft.designEnabled ? null : (
            <span
              data-testid={designReviewTestIds.settingsSwitchNote}
              className="max-w-xl text-ink-muted"
            >
              Design review needs Design to be on. Turn Design on first.
            </span>
          )}
          <FieldErrorText errors={errors} field="designReviewEnabled" />
        </div>
      </div>
    </Panel>
  );
}
