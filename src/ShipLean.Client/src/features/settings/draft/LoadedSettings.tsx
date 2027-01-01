import { createContext, useEffect, useRef, useState, type ReactNode } from 'react';
import { Navigate, useNavigate } from 'react-router-dom';
import type { ProjectDto, ProjectSettingsDto } from '@shiplean/core/api/projects';
import type { WorkItemTypeId } from '@shiplean/core/api/refs';
import { routePath, type ProjectSettingsTab } from '../../../routes';
import { useTopBar } from '../../../touch/TopBar';
import { useTouchShell } from '../../../touch/useTouchShell';
import { RitualsSettings } from '../../rituals/settings/RitualsSettings';
import { settingsTestIds } from '../testIds';
import { GeneralTab } from './GeneralTab';
import { MembersTab } from './MembersTab';
import { ReadOnlyBanner } from './ReadOnlyBanner';
import { SettingsHeader } from './SettingsHeader';
import { SprintsTab } from './SprintsTab';
import { SwitchUnitDialog } from './SwitchUnitDialog';
import { TabList } from './TabList';
import { SettingsIndex } from './touch/SettingsIndex';
import { SettingsSaveBar } from './touch/SettingsSaveBar';
import { useSettingsDraft } from './useSettingsDraft';
import type { DraftField, DraftTab } from './model';
import type { TabProps } from './tabProps';

/** What a tab's content outside this slice (the States tab) reads and writes: the one draft, never its own copy. */
export interface SettingsDraftContextValue extends TabProps {
  settings: ProjectSettingsDto;
  /** The error Save last jumped to, so a tab can bring the field into view before it is focused. */
  focus: FocusRequest | undefined;
}

export interface FocusRequest {
  tab: DraftTab;
  field: DraftField;
  type?: WorkItemTypeId;
}

export const SettingsDraftContext = createContext<SettingsDraftContextValue | undefined>(undefined);

// The frame once the settings are loaded: one draft behind every tab, one Save. States and Integrations are other
// slices' content, shown untouched on their tabs. At touch there is no header or tab row: with no tab the index lists
// the panes, and each pane is a sub-page with ‹ back to it (SHIP-1809 P1, P2). No tab is the index only at touch.
export function LoadedSettings({
  project,
  settings,
  tab,
  states,
  integrations,
  demos,
  inspection = null,
}: {
  project: ProjectDto;
  settings: ProjectSettingsDto;
  tab: ProjectSettingsTab | undefined;
  states: ReactNode;
  integrations: ReactNode;
  demos: ReactNode;
  inspection?: ReactNode;
}) {
  const navigate = useNavigate();
  const { touch } = useTouchShell();
  useTopBar(
    touch && tab !== undefined
      ? { back: { to: routePath('projectSettingsIndex', { key: project.key }), label: 'Settings' } }
      : {},
  );
  const readOnly = project.role !== 'admin';
  const { draft, setDraft, changes, errors, unitSwitch, stale, saving, saveError, save, discard } =
    useSettingsDraft(project.id, settings);
  const [asking, setAsking] = useState(false);
  // A teammate's same switch takes the question away; it must not come back when another unit is picked.
  if (asking && unitSwitch === undefined) setAsking(false);
  const main = useRef<HTMLElement>(null);
  // Where the focus was when Save was pressed. Noted then: the browser drops it as soon as the field is disabled.
  const pressedIn = useRef<Element>(null);
  // Saving disables the button that was pressed and the fields: focus goes to the page, not the body, and back to where
  // it was when the save ends, unless the person has moved it since.
  useEffect(() => {
    if (!saving) return undefined;
    const page = main.current;
    page?.focus();
    return () => {
      if (document.activeElement === page && pressedIn.current instanceof HTMLElement)
        pressedIn.current.focus();
    };
  }, [saving]);
  const [focusRequest, setFocusRequest] = useState<FocusRequest>();
  const focused = useRef(focusRequest);

  // After Save jumped to another tab, focus the field once its tab is on screen.
  useEffect(() => {
    if (focusRequest === undefined || focusRequest === focused.current || focusRequest.tab !== tab)
      return;
    focused.current = focusRequest;
    document.getElementById(`settings-field-${focusRequest.field}`)?.focus();
  }, [focusRequest, tab]);

  const jumpTo = (target: DraftTab) => {
    if (target !== tab)
      void navigate(routePath('projectSettings', { key: project.key, tab: target }));
  };

  const commit = async () => {
    pressedIn.current = document.activeElement;
    const result = await save();
    const first = result.ok ? undefined : result.errors[0];
    if (first === undefined) return;
    jumpTo(first.tab);
    setFocusRequest({ tab: first.tab, field: first.field, type: first.type });
  };

  // Another estimate unit is asked about first; everything else saves at once.
  const submit = () => {
    if (saving) return;
    if (unitSwitch === undefined) void commit();
    else setAsking(true);
  };

  useEffect(() => {
    if (readOnly) return;
    const onKey = (event: KeyboardEvent) => {
      if ((event.ctrlKey || event.metaKey) && event.key === 's') {
        event.preventDefault();
        if (changes.length > 0) submit();
      }
    };
    window.addEventListener('keydown', onKey);
    return () => window.removeEventListener('keydown', onKey);
  });

  const dirty = new Set<DraftTab>(changes.map((c) => c.tab));
  const admins = draft.members.filter((m) => m.role === 'admin').map((m) => m.user.name);
  const changedMembers = new Set(
    changes.flatMap((c) => (c.memberId === undefined ? [] : [c.memberId])),
  );
  const errored = new Set<DraftTab>(errors.map((e) => e.tab));
  const tabProps = { draft, setDraft, readOnly, errors };
  // The saved setting, not the draft: the tab goes when the change is saved.
  const sprintsOn = settings.general.sprintsEnabled !== false;

  return (
    <div className="flex h-full min-h-0 flex-col touch:h-auto">
      {touch ? null : (
        <SettingsHeader
          projectName={project.name}
          changes={changes}
          onJump={(change) => jumpTo(change.tab)}
          readOnly={readOnly}
          saving={saving}
          errorCount={errors.length}
          onSave={submit}
          onDiscard={discard}
        />
      )}
      <div className="grid min-h-0 flex-1 grid-cols-[200px_minmax(0,1fr)] touch:grid-cols-[minmax(0,1fr)]">
        {touch || tab === undefined ? null : (
          <TabList
            projectKey={project.key}
            active={tab}
            dirty={dirty}
            errored={errored}
            sprintsOn={sprintsOn}
          />
        )}
        <main
          ref={main}
          tabIndex={-1}
          className="min-h-0 overflow-auto p-4 focus:outline-none touch:overflow-visible touch:p-0"
        >
          <span role="status" className="sr-only">
            {saving ? 'Saving…' : ''}
          </span>
          {readOnly ? <ReadOnlyBanner projectName={project.name} admins={admins} /> : null}
          {saveError === undefined ? null : (
            <div
              role="alert"
              data-testid={settingsTestIds.saveError}
              className="mb-4 rounded-panel border border-alert px-4 py-2 text-[length:var(--text-sm)] text-alert"
            >
              {saveError}
            </div>
          )}
          {stale ? (
            <div
              data-testid={settingsTestIds.staleNotice}
              className="mb-4 rounded-panel border border-edge px-4 py-2 text-[length:var(--text-sm)] text-ink"
            >
              A teammate saved these settings; your edits were kept on top of theirs.
            </div>
          ) : null}
          {tab === undefined && (
            <SettingsIndex
              projectKey={project.key}
              projectName={project.name}
              memberCount={draft.members.length}
              dirty={dirty}
              errored={errored}
              estimateUnit={settings.sprints.estimateUnit ?? 'points'}
              sprintsOn={sprintsOn}
            />
          )}
          {tab === 'sprints' && !sprintsOn ? (
            <Navigate
              to={routePath('projectSettings', { key: project.key, tab: 'general' })}
              replace
            />
          ) : null}
          {/* A save takes seconds and replaces the draft, so nothing in it can be edited meanwhile. */}
          <fieldset disabled={saving} className="contents">
            {tab === 'general' && (
              <GeneralTab
                project={project}
                saved={settings}
                agentConnections={settings.general.agentConnections}
                {...tabProps}
              />
            )}
            {tab === 'members' && <MembersTab {...tabProps} changedMembers={changedMembers} />}
            {tab === 'sprints' && sprintsOn && <SprintsTab project={project} {...tabProps} />}
            {tab === 'rituals' && (
              <RitualsSettings project={project} saved={settings.general} {...tabProps} />
            )}
            <SettingsDraftContext.Provider value={{ settings, focus: focusRequest, ...tabProps }}>
              {tab === 'states' && states}
            </SettingsDraftContext.Provider>
          </fieldset>
          <SettingsDraftContext.Provider value={{ settings, focus: focusRequest, ...tabProps }}>
            {tab === 'integrations' && integrations}
            {tab === 'demos' && demos}
            {tab === 'inspection' && inspection}
          </SettingsDraftContext.Provider>
          {/* Demos and Inspection have their own Save; the tab dots still show the draft is dirty. */}
          {readOnly || tab === 'demos' || tab === 'inspection' ? null : (
            <SettingsSaveBar
              changes={changes}
              saving={saving}
              onJump={(change) => jumpTo(change.tab)}
              onSave={submit}
              onDiscard={discard}
            />
          )}
          {asking && unitSwitch !== undefined ? (
            <SwitchUnitDialog
              projectId={project.id}
              to={unitSwitch}
              sprintsOn={draft.sprintsEnabled}
              onCancel={() => setAsking(false)}
              onConfirm={() => {
                setAsking(false);
                void commit();
              }}
            />
          ) : null}
        </main>
      </div>
    </div>
  );
}
