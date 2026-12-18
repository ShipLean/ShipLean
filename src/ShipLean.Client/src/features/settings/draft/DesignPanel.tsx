import { settingsTestIds } from '../testIds';
import { Panel } from './Panel';
import type { TabProps } from './tabProps';

export function DesignPanel({
  projectKey,
  draft,
  setDraft,
  readOnly,
}: Pick<TabProps, 'draft' | 'setDraft' | 'readOnly'> & { projectKey: string }) {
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
      </div>
    </Panel>
  );
}
