import { type ReactNode, useEffect, useRef, useState } from 'react';
import { shortcutLabel } from '../../quickSearch/host/shortcutLabel';
import { useQuickSearch } from '../../quickSearch/host/useQuickSearch';
import { useLocation } from 'react-router-dom';
import { matchRoute, routePath } from '../../../routes';
import { ProjectPicker } from '../ProjectPicker/ProjectPicker';
import { ProjectPickerSheet } from '../ProjectPicker/ProjectPickerSheet';
import { useTouchShell } from '../../../touch/useTouchShell';
import { shellTestIds as ids } from '../testIds';
import { UserMenu } from '../UserMenu/UserMenu';
import { useShellProject } from '../useShellProject';
import { useSprintsEnabled } from '../useSprintsEnabled';
import { LevelsSubmenu } from './LevelsSubmenu';
import { NavItem } from './NavItem';
import { ProjectButton } from './ProjectButton';
import {
  backlogsRoutes,
  boardsRoutes,
  designRoutes,
  findingsRoutes,
  inspectionRoutes,
  meetingsRoutes,
  retrosRoutes,
  ritualsRoutes,
  sprintsRoutes,
  taskBoardsRoutes,
} from './sections';
import { InspectionSubmenu } from './InspectionSubmenu';
import { inspectionMetricsTestIds } from '../../inspectionMetrics/testIds';
import { DesignIcon } from '../../design/DesignIcon';
import { designTestIds } from '../../design/testIds';
import { DesignSubmenu } from './DesignSubmenu';
import { findingsTestIds } from '../../findings/testIds';
import { meetingsTestIds } from '../../meetings/testIds';
import { MeetingsIcon } from './MeetingsIcon';
import { RetrosSubmenu } from './RetrosSubmenu';
import { RitualsMenuItem } from './RitualsMenuItem';
import { SprintsSubmenu } from './SprintsSubmenu';

// The frame's left side: the ShipLean mark, the project button and its picker, the sections of the project and the
// signed-in user. At 900px and below it is the touch drawer's body: every section's sub-pages show whichever section you
// are in, and the picker is a bottom sheet over the drawer.
// `wordmarkEnd` goes at the end of the ShipLean wordmark row: the touch drawer puts its Close there (SHELL-13).
export function SideMenu({ wordmarkEnd }: { wordmarkEnd?: ReactNode } = {}) {
  const { pathname, search } = useLocation();
  const route = matchRoute(pathname, search);
  const { key, project } = useShellProject();
  const { touch } = useTouchShell();
  const [picking, setPicking] = useState(false);
  const side = useRef<HTMLElement>(null);
  const button = useRef<HTMLButtonElement>(null);

  // Opening quick search puts the picker away.
  const { open: openQuickSearch, isOpen: searching } = useQuickSearch();
  const [sawSearching, setSawSearching] = useState(searching);
  if (sawSearching !== searching) {
    setSawSearching(searching);
    if (searching) setPicking(false);
  }

  // The touch sheet sits outside the side menu and closes from its own scrim.
  useEffect(() => {
    if (!picking || touch) return;
    const close = (event: MouseEvent) => {
      if (!side.current?.contains(event.target as Node)) setPicking(false);
    };
    document.addEventListener('mousedown', close);
    return () => document.removeEventListener('mousedown', close);
  }, [picking, touch]);

  // The shortcut opens quick search in the same render that puts the picker away, and the dialog takes focus's way back
  // from whatever has it then. Moving focus to the project button first (capture runs ahead of the shortcut's own
  // listener) leaves it a control that stays.
  useEffect(() => {
    if (!picking) return;
    const onShortcut = (event: KeyboardEvent) => {
      if ((event.ctrlKey || event.metaKey) && !event.shiftKey && event.key.toLowerCase() === 'p') {
        button.current?.focus();
      }
    };
    window.addEventListener('keydown', onShortcut, true);
    return () => window.removeEventListener('keydown', onShortcut, true);
  }, [picking]);

  const closePicker = () => {
    setPicking(false);
    button.current?.focus();
  };
  const label = shortcutLabel();
  const is = (ids_: readonly string[]) => route !== undefined && ids_.includes(route.id);
  const shows = (ids_: readonly string[]) => touch || is(ids_);
  const sprintsOn = useSprintsEnabled();
  const backlogs = sprintsOn
    ? backlogsRoutes
    : backlogsRoutes.filter((id) => id !== 'featureBoard');

  return (
    <aside
      ref={side}
      data-testid={ids.sideMenu}
      aria-label="Project navigation"
      className="relative z-20 flex w-(--sidebar-width) flex-none flex-col gap-0.5 border-r border-edge bg-sunken p-2 touch:min-h-0 touch:overflow-y-auto"
    >
      <div
        data-testid={ids.sideMenuWordmark}
        className="flex min-h-[26px] shrink-0 items-center justify-between"
      >
        <span className="flex items-center gap-[7px] px-2 text-[length:var(--text-sm)] font-bold tracking-tight text-ink-muted">
          <i className="inline-block size-3.5 rounded-[4px] bg-signal" />
          ShipLean
        </span>
        <button
          type="button"
          data-testid={ids.searchButton}
          aria-label="Quick search"
          title={`Quick search (${label})`}
          className="flex h-[22px] items-center gap-1 rounded-control border border-edge bg-panel px-1.5 font-mono touch:hidden text-[length:var(--text-2xs)] text-ink-muted hover:border-signal hover:text-ink"
          onClick={openQuickSearch}
        >
          <SearchIcon className="size-3" />
          {label}
        </button>
        {wordmarkEnd}
      </div>
      <ProjectButton
        ref={button}
        projectKey={key}
        project={project}
        open={picking}
        onClick={() => setPicking(!picking)}
      />
      {key ? (
        <>
          <NavItem
            icon="☰"
            testId={ids.navBacklogs}
            to={routePath('storiesBacklog', { key })}
            active={is(backlogs)}
          >
            Backlogs
          </NavItem>
          {shows(backlogs) ? (
            <LevelsSubmenu section="backlogs" projectKey={key} route={route} />
          ) : null}
          <NavItem
            icon="▦"
            testId={ids.navBoards}
            to={routePath('storiesBoard', { key })}
            active={is(boardsRoutes)}
          >
            Boards
          </NavItem>
          {shows(boardsRoutes) ? (
            <LevelsSubmenu section="boards" projectKey={key} route={route} />
          ) : null}
          {project?.designEnabled ? (
            <>
              <NavItem
                icon={<DesignIcon />}
                testId={designTestIds.menuItem}
                to={routePath('designOverview', { key })}
                active={is(designRoutes)}
              >
                Design
              </NavItem>
              {shows(designRoutes) ? <DesignSubmenu projectKey={key} route={route} /> : null}
            </>
          ) : null}
          {sprintsOn ? (
            <>
              <NavItem
                icon="◷"
                testId={ids.navSprints}
                to={routePath('sprints', { key })}
                active={is(sprintsRoutes)}
              >
                Sprints
              </NavItem>
              {project && shows(sprintsRoutes) ? (
                <SprintsSubmenu projectId={project.id} projectKey={key} route={route} />
              ) : null}
            </>
          ) : (
            <NavItem
              icon="▤"
              testId={ids.navTaskBoards}
              to={routePath('taskBoards', { key })}
              active={is(taskBoardsRoutes)}
            >
              Task boards
            </NavItem>
          )}
          <NavItem
            icon="↺"
            testId={ids.navRetrospectives}
            to={routePath('retros', { key })}
            active={is(retrosRoutes)}
          >
            Retrospectives
          </NavItem>
          {project && shows(retrosRoutes) ? (
            <RetrosSubmenu
              projectId={project.id}
              projectKey={key}
              route={route}
              counted={is(retrosRoutes)}
            />
          ) : null}
          {project?.meetingsEnabled ? (
            <NavItem
              icon={<MeetingsIcon />}
              testId={meetingsTestIds.menuItem}
              to={routePath('meetings', { key })}
              active={is(meetingsRoutes)}
            >
              Meetings
            </NavItem>
          ) : null}
          <NavItem
            icon="◔"
            testId={inspectionMetricsTestIds.menuItem}
            to={routePath('inspectionMetrics', { key })}
            active={is(inspectionRoutes)}
          >
            Inspection
          </NavItem>
          {shows(inspectionRoutes) ? <InspectionSubmenu projectKey={key} route={route} /> : null}
          {project?.findingsEnabled ? (
            <NavItem
              icon="◎"
              testId={findingsTestIds.menuItem}
              to={routePath('findings', { key })}
              active={is(findingsRoutes)}
            >
              Findings
            </NavItem>
          ) : null}
          <NavItem
            icon="✎"
            testId={ids.navWaysOfWorking}
            to={routePath('waysOfWorking', { key })}
            active={route?.id === 'waysOfWorking'}
          >
            Ways of working
          </NavItem>
          {project?.ritualsEnabled ? (
            <RitualsMenuItem projectId={project.id} projectKey={key} active={is(ritualsRoutes)} />
          ) : null}
          <NavItem
            icon="⇪"
            testId={ids.navJiraImport}
            to={routePath('jiraImport', { key })}
            active={route?.id === 'jiraImport'}
          >
            Jira import
          </NavItem>
          <NavItem
            icon="⚙"
            testId={ids.navSettings}
            to={routePath('projectSettingsIndex', { key })}
            active={route?.id === 'projectSettings' || route?.id === 'projectSettingsIndex'}
          >
            Settings
          </NavItem>
        </>
      ) : null}
      <UserMenu />
      {picking && touch ? <ProjectPickerSheet currentKey={key} onClose={closePicker} /> : null}
      {picking && !touch ? <ProjectPicker currentKey={key} onClose={closePicker} /> : null}
    </aside>
  );
}

function SearchIcon({ className }: { className: string }) {
  return (
    <svg
      viewBox="0 0 16 16"
      className={className}
      fill="none"
      stroke="currentColor"
      strokeWidth="1.6"
      aria-hidden="true"
    >
      <circle cx="7" cy="7" r="4.5" />
      <path d="m10.5 10.5 3.5 3.5" strokeLinecap="round" />
    </svg>
  );
}
