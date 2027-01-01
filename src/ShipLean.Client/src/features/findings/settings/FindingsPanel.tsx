import { appNameFrom } from '../../settings/draft/model';
import { Panel } from '../../settings/draft/Panel';
import type { TabProps } from '../../settings/draft/tabProps';
import { findingsTestIds } from '../testIds';

const code = 'font-mono';

export function FindingsPanel({
  projectKey,
  savedName,
  draft,
  setDraft,
  readOnly,
  errors,
}: Pick<TabProps, 'draft' | 'setDraft' | 'readOnly' | 'errors'> & {
  projectKey: string;
  /** The saved app name, or null when the project never had one. */
  savedName: string | null;
}) {
  const error = errors.find((e) => e.field === 'findingsAppName');
  // Unticking hides the name, so an edit to it is dropped with it: nothing unseen is saved or counted.
  const turn = (on: boolean) =>
    setDraft((d) => {
      const shown = on ? d.findingsAppName.trim() || appNameFrom(d.name) : (savedName ?? '');
      return { ...d, findingsEnabled: on, findingsAppName: shown };
    });
  return (
    <Panel title="Findings" badge="Admins only" testId={findingsTestIds.settingsPanel}>
      <div className="grid justify-items-start gap-2 text-[length:var(--text-sm)]">
        <label className="flex items-center gap-2 font-medium text-ink">
          <input
            type="checkbox"
            data-testid={findingsTestIds.settingsEnabled}
            className="touch:size-[var(--touch-target)]"
            checked={draft.findingsEnabled}
            disabled={readOnly}
            onChange={(e) => turn(e.target.checked)}
          />
          Collect findings for {projectKey}
        </label>
        <span className="max-w-xl text-ink-muted">
          Adds Findings to the side menu: which features people and agents use in the apps this
          project makes. Turns on <code className={code}>findings_guide</code> and{' '}
          <code className={code}>findings_report</code> for agents. Off for every project until an
          admin turns it on. Turning it off stops collecting and deletes nothing.
        </span>
        {draft.findingsEnabled ? (
          <>
            <div className="grid w-full max-w-[280px] gap-1 touch:max-w-none">
              <label htmlFor="settings-field-findingsAppName" className="font-medium text-ink">
                App name
              </label>
              <input
                id="settings-field-findingsAppName"
                data-testid={findingsTestIds.settingsAppName}
                className="h-7 w-full rounded-control border border-edge bg-panel px-2 text-ink disabled:opacity-60 touch:min-h-[var(--touch-target)]"
                value={draft.findingsAppName}
                maxLength={60}
                disabled={readOnly}
                autoComplete="off"
                spellCheck={false}
                aria-invalid={error !== undefined}
                aria-describedby={
                  error === undefined ? undefined : 'settings-error-findingsAppName'
                }
                onChange={(e) => setDraft((d) => ({ ...d, findingsAppName: e.target.value }))}
              />
              {error === undefined ? null : (
                <div
                  id="settings-error-findingsAppName"
                  data-testid={findingsTestIds.settingsAppNameError}
                  role="alert"
                  className="text-alert"
                >
                  {error.message}
                </div>
              )}
            </div>
            <span className="max-w-xl text-ink-muted">
              The name the app sends with its counts. It has to match the name in the app’s code.
              Capital letters don’t matter.
            </span>
          </>
        ) : null}
      </div>
    </Panel>
  );
}
