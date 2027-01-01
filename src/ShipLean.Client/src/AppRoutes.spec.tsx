import { expect, test } from '@playwright/experimental-ct-react';
import { FEATURE_VIEW } from './features/featureBoard/ct/fixtures';
import { stubFeatureBoard } from './features/featureBoard/ct/stubFeatureBoard';
import { AppRoutes } from './AppRoutes';
import { meDto, stubInstance, stubJson } from './features/auth/authFixtures';
import { agentsTestIds } from './features/agents/testIds';
import { validQuery } from './features/mobileSignIn/fixtures';
import { mobileSignInTestIds } from './features/mobileSignIn/testIds';
import { stubAnalyticsApi } from './features/settings/instance/analytics/ct/analyticsStub';
import { settingsTestIds } from './features/settings/testIds';
import { taskChangesTestIds } from './features/taskChanges/testIds';
import { designTestIds } from './features/design/testIds';
import { meetingsTestIds } from './features/meetings/testIds';
import { ritualFixtures } from './features/rituals/fixtures';
import { stubRituals } from './features/rituals/ct/stubRituals';
import { ritualsTestIds } from './features/rituals/testIds';
import { findingsTestIds } from './features/findings/testIds';
import { inspectionMetricsTestIds } from './features/inspectionMetrics/testIds';
import { pagesTestIds } from './features/pages/testIds';
import { RouteHistoryHarness } from './pages/ct/RouteHistoryHarness';
import { routeHistoryIds } from './pages/ct/routeHistoryIds';
import { stubProjectApi } from './pages/pagesFixtures';
import { projectSettings } from './pages/screenshots/fixtures/workItemSettings';
import type { RouteId } from './routes';
import { appTestIds } from './testIds';

test('AppRoutes_WhenLoginOpened_ShouldRenderTheLoginPage', async ({ mount, page }) => {
  await stubInstance(page);
  await mount(<AppRoutes />, { hooksConfig: { fullWindow: true, route: '/login' } });
  await expect(page.getByTestId(appTestIds.loginPage)).toBeVisible();
  await expect(page.getByRole('heading', { name: 'Sign in' })).toBeVisible();
});

// Updated for the pages: the project route now renders the backlog page where the placeholder was.
test('AppRoutes_WhenProjectRouteOpened_ShouldRenderTheShell', async ({ mount, page }) => {
  await stubProjectApi(page);
  await mount(<AppRoutes />, {
    hooksConfig: { fullWindow: true, route: '/p/SHIP/backlogs/stories' },
  });
  await expect(page.getByTestId(appTestIds.shellTopBar)).toBeVisible();
  await expect(page.getByTestId(pagesTestIds.backlogPage)).toBeVisible();
});

test('Routes_WhenAuthorizeOpened_ShouldExist', async ({ mount, page }) => {
  await stubProjectApi(page);
  await mount(<AppRoutes />, {
    hooksConfig: { fullWindow: true, route: '/authorize?request=r-1' },
  });
  await expect(page.getByTestId(agentsTestIds.authorizePage)).toBeVisible();
});

test('AppRoutes_WhenRootOpened_ShouldRedirectToLogin', async ({ mount, page }) => {
  await stubInstance(page);
  await stubJson(page, '/api/me', meDto({ hasProjects: false }));
  await mount(<AppRoutes />, { hooksConfig: { fullWindow: true, route: '/' } });
  await expect(page.getByTestId(appTestIds.loginPage)).toBeVisible();
});

// An address for every route id, and the root each one renders. Only the scaffold roots are asserted, never what the
// shell around them draws.
const scaffolds: Record<RouteId, { path: string; testId: string }> = {
  login: { path: '/login', testId: appTestIds.loginPage },
  newProject: { path: '/projects/new', testId: pagesTestIds.newProjectPage },
  instanceSettings: { path: '/instance/users', testId: pagesTestIds.instanceSettingsPage },
  profile: { path: '/profile', testId: pagesTestIds.profilePage },
  importStart: { path: '/import', testId: pagesTestIds.importPage },
  authorize: { path: '/authorize?request=r-1', testId: agentsTestIds.authorizePage },
  mobileSignIn: { path: `/mobile/sign-in?${validQuery}`, testId: mobileSignInTestIds.page },
  storiesBacklog: { path: '/p/SHIP/backlogs/stories', testId: pagesTestIds.backlogPage },
  featuresBacklog: { path: '/p/SHIP/backlogs/features', testId: pagesTestIds.backlogPage },
  epicsBacklog: { path: '/p/SHIP/backlogs/epics', testId: pagesTestIds.backlogPage },
  workItem: { path: '/p/SHIP/items/SHIP-141', testId: pagesTestIds.workItemPage },
  agentRun: { path: '/p/SHIP/items/SHIP-101/runs/sess-1', testId: pagesTestIds.agentRunPage },
  workItemAttachment: {
    path: '/p/SHIP/items/SHIP-101/attachments/a1',
    testId: pagesTestIds.attachmentPage,
  },
  taskChanges: { path: '/p/SHIP/items/SHIP-142/changes', testId: taskChangesTestIds.page },
  featureBoard: {
    path: '/p/SHIP/items/SHIP-101/board',
    testId: pagesTestIds.featureBoardPage,
  },
  featureTimeline: {
    path: '/p/SHIP/items/SHIP-99/timeline',
    testId: pagesTestIds.featureTimelinePage,
  },
  featureDemo: { path: '/p/SHIP/items/SHIP-99/demo', testId: pagesTestIds.featureDemoPage },
  taskBoards: { path: '/p/SHIP/task-boards', testId: pagesTestIds.taskBoardsPage },
  noFeatureBoard: { path: '/p/SHIP/task-boards/none', testId: pagesTestIds.noFeatureBoardPage },
  storiesBoard: { path: '/p/SHIP/boards/stories', testId: pagesTestIds.boardPage },
  featuresBoard: { path: '/p/SHIP/boards/features', testId: pagesTestIds.boardPage },
  epicsBoard: { path: '/p/SHIP/boards/epics', testId: pagesTestIds.boardPage },
  sprints: { path: '/p/SHIP/sprints', testId: pagesTestIds.sprintsPage },
  sprintBacklog: {
    path: '/p/SHIP/sprints/sprint-24/backlog',
    testId: pagesTestIds.sprintBacklogPage,
  },
  taskboard: { path: '/p/SHIP/sprints/sprint-24/taskboard', testId: pagesTestIds.taskboardPage },
  capacity: { path: '/p/SHIP/sprints/sprint-24/capacity', testId: pagesTestIds.capacityPage },
  sprintRetro: { path: '/p/SHIP/sprints/sprint-24/retro', testId: pagesTestIds.sprintRetroPage },
  sprintDemo: { path: '/p/SHIP/sprints/sprint-24/demo', testId: pagesTestIds.sprintDemoPage },
  retros: { path: '/p/SHIP/retros', testId: pagesTestIds.retrosPage },
  retroFeatures: { path: '/p/SHIP/retros/features', testId: pagesTestIds.retroFeaturesPage },
  retroItem: { path: '/p/SHIP/retros/items/SHIP-141', testId: pagesTestIds.retroItemPage },
  retroInsights: { path: '/p/SHIP/retros/insights', testId: pagesTestIds.retroInsightsPage },
  meetings: { path: '/p/SHIP/meetings', testId: meetingsTestIds.meetingsPage },
  meeting: { path: '/p/SHIP/meetings/SHIP-2400', testId: meetingsTestIds.meetingPage },
  rituals: { path: '/p/SHIP/rituals', testId: ritualsTestIds.ritualsPage },
  ritualNew: { path: '/p/SHIP/rituals/new', testId: ritualsTestIds.ritualNewPage },
  ritual: { path: '/p/SHIP/rituals/rit-1', testId: ritualsTestIds.ritualPage },
  ritualEdit: { path: '/p/SHIP/rituals/rit-1/edit', testId: ritualsTestIds.ritualEditPage },
  designOverview: { path: '/p/SHIP/design', testId: designTestIds.overviewPage },
  designTokens: { path: '/p/SHIP/design/tokens', testId: designTestIds.tokensPage },
  designMockups: { path: '/p/SHIP/design/mockups', testId: designTestIds.mockupsPage },
  designMockup: { path: '/p/SHIP/design/mockups/SHIP-104', testId: designTestIds.mockupPage },
  inspectionMetrics: { path: '/p/SHIP/inspection', testId: inspectionMetricsTestIds.page },
  findings: { path: '/p/SHIP/findings', testId: findingsTestIds.page },
  waysOfWorking: { path: '/p/SHIP/ways-of-working', testId: pagesTestIds.waysOfWorkingPage },
  jiraImport: { path: '/p/SHIP/import', testId: pagesTestIds.importPage },
  projectSettings: {
    path: '/p/SHIP/settings/states',
    testId: pagesTestIds.projectSettingsPage,
  },
  // Above 900px the tab-less address goes to General.
  projectSettingsIndex: { path: '/p/SHIP/settings', testId: pagesTestIds.projectSettingsPage },
};

for (const [id, scaffold] of Object.entries(scaffolds)) {
  test(`Routes_WhenEachOpened_ShouldRenderScaffoldRoot_${id}`, async ({ mount, page }) => {
    await stubProjectApi(page);
    await mount(<AppRoutes />, { hooksConfig: { fullWindow: true, route: scaffold.path } });
    await expect(page.getByTestId(scaffold.testId)).toBeVisible();
  });
}

// A shell has no size until its screen fills it, so it is attached rather than visible.
for (const id of ['taskBoards', 'noFeatureBoard', 'featureDemo'] as const) {
  test(`Routes_WhenEachNewUrlIsOpened_ShouldShowItsShell_${id}`, async ({ mount, page }) => {
    await stubProjectApi(page);
    await mount(<AppRoutes />, { hooksConfig: { fullWindow: true, route: scaffolds[id].path } });
    await expect(page.getByTestId(scaffolds[id].testId)).toBeAttached();
    await expect(page.getByTestId(pagesTestIds.notFound)).toHaveCount(0);
  });
}

// SHIP-2676 C8: every Rituals route opens its page with the right heading and a body that is still empty.
const ritualId = ritualFixtures.ritual.id;
const ritualHeadings = [
  { route: '/p/SHIP/rituals', heading: 'Rituals', body: null },
  { route: '/p/SHIP/rituals/new', heading: 'New ritual', body: ritualsTestIds.form },
  {
    route: `/p/SHIP/rituals/${ritualId}`,
    heading: ritualFixtures.ritual.name,
    body: ritualsTestIds.pageBody,
  },
  {
    route: `/p/SHIP/rituals/${ritualId}/edit`,
    heading: 'Edit ritual',
    body: ritualsTestIds.form,
  },
] as const;
for (const { route, heading, body } of ritualHeadings) {
  test(`Rituals_WhenOpened_ShouldShowTheHeading_${route.replace(/[^a-z]+/gi, '_')}`, async ({
    mount,
    page,
  }) => {
    await stubProjectApi(page);
    await stubRituals(page);
    await mount(<AppRoutes />, { hooksConfig: { fullWindow: true, route } });
    await expect(page.getByRole('heading', { level: 1, name: heading })).toBeVisible();
    // The bodies are placeholders with no size yet, so they are attached, not visible.
    if (body !== null) await expect(page.getByTestId(body)).toBeAttached();
  });
}

// The new ritual page asks the form's read to find a turned-off project (the form needs it anyway), never the whole list.
test('RitualNew_WhenOpened_ShouldNotReadTheList', async ({ mount, page }) => {
  await stubProjectApi(page);
  const { requests } = await stubRituals(page);
  await mount(<AppRoutes />, { hooksConfig: { fullWindow: true, route: '/p/SHIP/rituals/new' } });
  await expect(page.getByTestId(ritualsTestIds.form)).toBeAttached();
  await expect
    .poll(() => requests.map((r) => `${r.method} ${r.url}`))
    .toEqual([
      'GET /api/projects/id-SHIP/rituals/form',
      'POST /api/projects/id-SHIP/rituals/schedule-preview',
    ]);
});

// The page waits for the form's read alone. Only the loaded form reads the ritual, for who it runs as, and the schedule's preview.
test('RitualEdit_WhenOpened_ShouldAskTheFormNotTheRitual', async ({ mount, page }) => {
  await stubProjectApi(page);
  const { requests } = await stubRituals(page);
  let answerTheForm = () => {};
  const held = new Promise<void>((resolve) => {
    answerTheForm = resolve;
  });
  // The stub notes a request when it answers it, so one the page sent beside the form's comes before it in the list.
  await page.route('**/rituals/form?*', async (route) => {
    await held;
    await route.fallback();
  });
  const asked = page.waitForRequest('**/rituals/form?*');
  await mount(<AppRoutes />, {
    hooksConfig: { fullWindow: true, route: `/p/SHIP/rituals/${ritualId}/edit` },
  });
  await asked;
  await expect(page.getByTestId(ritualsTestIds.form)).toBeAttached();
  answerTheForm();
  await expect
    .poll(() => requests.map((r) => `${r.method} ${r.url}`))
    .toEqual([
      `GET /api/projects/id-SHIP/rituals/form?ritualId=${ritualId}`,
      `GET /api/projects/id-SHIP/rituals/${ritualId}`,
      'POST /api/projects/id-SHIP/rituals/schedule-preview',
    ]);
});

test('Rituals_WhenListOpened_ShouldMountTheListSlotAndNoDisabledMessage', async ({
  mount,
  page,
}) => {
  await stubProjectApi(page);
  await stubRituals(page);
  await mount(<AppRoutes />, { hooksConfig: { fullWindow: true, route: '/p/SHIP/rituals' } });
  await expect(page.getByTestId(ritualsTestIds.list)).toBeAttached();
  await expect(page.getByTestId(ritualsTestIds.disabled)).toHaveCount(0);
});

for (const route of ['/p/SHIP/rituals', '/p/SHIP/rituals/new', `/p/SHIP/rituals/${ritualId}`]) {
  test(`Rituals_WhenTheProjectHasThemOff_ShouldShowTheTurnedOffMessage_${route.replace(/[^a-z]+/gi, '_')}`, async ({
    mount,
    page,
  }) => {
    await stubProjectApi(page);
    await page.route(/\/api\/projects\/[^/]+\/rituals(\/.*)?$/, (r) =>
      r.fulfill({
        status: 403,
        json: { error: 'Rituals are turned off.', code: 'rituals_disabled' },
      }),
    );
    await mount(<AppRoutes />, { hooksConfig: { fullWindow: true, route } });
    await expect(page.getByTestId(ritualsTestIds.disabled)).toBeVisible();
    await expect(page.getByTestId(ritualsTestIds.list)).toHaveCount(0);
    await expect(page.getByTestId(ritualsTestIds.pageBody)).toHaveCount(0);
  });
}

test('Ritual_WhenItDoesNotExist_ShouldShowNotFound', async ({ mount, page }) => {
  await stubProjectApi(page);
  await page.route(/\/api\/projects\/[^/]+\/rituals\/.*$/, (r) =>
    r.fulfill({ status: 404, json: { error: 'Not found.', code: 'not_found' } }),
  );
  await mount(<AppRoutes />, {
    hooksConfig: { fullWindow: true, route: '/p/SHIP/rituals/missing' },
  });
  await expect(page.getByTestId(pagesTestIds.notFound)).toBeVisible();
  await expect(page.getByTestId(ritualsTestIds.pageBody)).toHaveCount(0);
});

test('Backlog_WhenUnknownKey_ShouldShowNotFound', async ({ mount, page }) => {
  await stubProjectApi(page);
  await mount(<AppRoutes />, {
    hooksConfig: { fullWindow: true, route: '/p/PART/backlogs/stories' },
  });
  await expect(page.getByTestId(pagesTestIds.notFound)).toBeVisible();
  await expect(page.getByTestId(pagesTestIds.backlogPage)).toHaveCount(0);
});

test('Routes_WhenUnknownProjectRoute_ShouldShowNotFound', async ({ mount, page }) => {
  await stubProjectApi(page);
  await mount(<AppRoutes />, { hooksConfig: { fullWindow: true, route: '/p/SHIP/nowhere' } });
  await expect(page.getByTestId(pagesTestIds.notFound)).toBeVisible();
});

test('Sprint_WhenUnknownId_ShouldShowNotFound', async ({ mount, page }) => {
  await stubProjectApi(page);
  await mount(<AppRoutes />, {
    hooksConfig: { fullWindow: true, route: '/p/SHIP/sprints/nope/backlog' },
  });
  await expect(page.getByTestId(pagesTestIds.notFound)).toBeVisible();
});

// The section the slot gets is pinned in pages/pageWiring.test.tsx; here the page must simply mount with the query.
test('Taskboard_WhenSettingsInQuery_ShouldPassSectionToSlot', async ({ mount, page }) => {
  await stubProjectApi(page);
  await mount(<AppRoutes />, {
    hooksConfig: { fullWindow: true, route: '/p/SHIP/sprints/sprint-24/taskboard?settings=fields' },
  });
  await expect(page.getByTestId(pagesTestIds.slotTaskboard)).toBeVisible();
  await expect(page.getByTestId(pagesTestIds.slotTaskboardSettings)).toBeVisible();
});

test('FeatureBoard_WhenSettingsInQuery_ShouldMountTheFeatureBoardSlots', async ({
  mount,
  page,
}) => {
  await stubProjectApi(page);
  await stubFeatureBoard(page, FEATURE_VIEW);
  await mount(<AppRoutes />, {
    hooksConfig: { fullWindow: true, route: '/p/SHIP/items/SHIP-101/board?settings=fields' },
  });
  await expect(page.getByTestId(pagesTestIds.slotFeatureBoard)).toBeVisible();
  await expect(page.getByTestId(pagesTestIds.slotTaskboardSettings)).toBeVisible();
  await expect(page.getByRole('dialog')).toBeVisible();
});

test('Backlog_WhenModeInQuery_ShouldMountThatModesSlot', async ({ mount, page }) => {
  await stubProjectApi(page);
  await mount(<AppRoutes />, {
    hooksConfig: { fullWindow: true, route: '/p/SHIP/backlogs/stories?mode=planning' },
  });
  await expect(page.getByTestId(pagesTestIds.slotPlanningMode)).toBeVisible();
  await expect(page.getByTestId(pagesTestIds.slotListMode)).toHaveCount(0);
});

test('Routes_WhenUnknownInstallPath_ShouldShowNotFound', async ({ mount, page }) => {
  await stubProjectApi(page);
  await mount(<AppRoutes />, { hooksConfig: { fullWindow: true, route: '/nowhere' } });
  await expect(page.getByTestId(pagesTestIds.notFound)).toBeVisible();
});

test('Backlog_WhenSprintsFailToLoad_ShouldStillRenderItsSlots', async ({ mount, page }) => {
  await stubProjectApi(page);
  await page.route('**/api/projects/*/sprints', (route) =>
    route.fulfill({
      status: 500,
      contentType: 'application/json',
      body: '{"error":"x","code":"internal_error"}',
    }),
  );
  await mount(<AppRoutes />, {
    hooksConfig: { fullWindow: true, route: '/p/SHIP/backlogs/stories' },
  });
  await expect(page.getByTestId(pagesTestIds.slotListMode)).toBeVisible();
  await expect(page.getByTestId(pagesTestIds.notFound)).toHaveCount(0);
  await expect(page.getByTestId(pagesTestIds.loadFailed)).toHaveCount(0);
});

// A failed refetch after a good load must not take the page down: the slots hold drafts and open dialogs.
for (const failing of ['by-key', 'sprints'] as const) {
  test(`Capacity_WhenRefetchOf_${failing}_Fails_ShouldKeepSlotsMounted`, async ({
    mount,
    page,
  }) => {
    await stubProjectApi(page);
    await mount(<AppRoutes />, {
      hooksConfig: { fullWindow: true, route: '/p/SHIP/sprints/sprint-24/capacity' },
    });
    await expect(page.getByTestId(pagesTestIds.slotCapacity)).toBeVisible();

    await page.route(
      failing === 'by-key' ? '**/api/projects/by-key/*' : '**/api/projects/*/sprints',
      (route) =>
        route.fulfill({
          status: 500,
          contentType: 'application/json',
          body: '{"error":"x","code":"internal_error"}',
        }),
    );
    const refetch = page.waitForResponse((response) => response.status() === 500);
    await page.evaluate(() => window.dispatchEvent(new Event('visibilitychange')));
    await refetch;

    await expect(page.getByTestId(pagesTestIds.slotCapacity)).toBeVisible();
    await expect(page.getByTestId(pagesTestIds.loadFailed)).toHaveCount(0);
  });
}

test('InstanceSettings_WhenOpened_ShouldLinkEveryTabAndMarkTheCurrentOne', async ({
  mount,
  page,
}) => {
  await stubProjectApi(page);
  await mount(<AppRoutes />, { hooksConfig: { fullWindow: true, route: '/instance/users' } });
  const tabs = page.getByTestId(pagesTestIds.instanceSettingsTab);
  await expect(tabs).toHaveText([
    'General',
    'Users',
    'Projects',
    'Integrations',
    'Analytics',
    'Inspection',
    'Agents',
    'Backups',
  ]);
  await expect(tabs.nth(4)).toHaveAttribute('href', '/instance/analytics');
  await expect(tabs.nth(5)).toHaveAttribute('href', '/instance/inspection');
  await expect(tabs.nth(6)).toHaveAttribute('href', '/instance/agents');
  await expect(tabs.nth(7)).toHaveAttribute('href', '/instance/backups');
  await expect(tabs.nth(1)).toHaveAttribute('aria-current', 'page');
});

test('InstanceSettings_WhenAnalyticsTabOpened_ShouldRenderTheAnalyticsSlot', async ({
  mount,
  page,
}) => {
  await stubProjectApi(page);
  await stubAnalyticsApi(page);
  await mount(<AppRoutes />, { hooksConfig: { fullWindow: true, route: '/instance/analytics' } });
  await expect(page.getByTestId(pagesTestIds.slotInstanceAnalytics)).toBeVisible();
  await expect(page.getByTestId(settingsTestIds.analyticsContainer)).toBeVisible();
});

// SHIP-1626 D2: above 900px the tab-less settings address is not the phone's pane index but General, where the tabs are
// the index. The redirect replaces, so Back leaves settings instead of landing on the redirect again, and the open
// item (?item=) goes with it.
test('ProjectSettings_WhenTabLessAddressOpenedOnDesktop_ShouldReplaceItWithGeneralKeepingTheItem', async ({
  mount,
  page,
}) => {
  await stubProjectApi(page);
  await page.route('**/api/projects/id-SHIP/settings', (route) =>
    route.fulfill({ json: projectSettings }),
  );
  await page.route('**/api/holidays/countries', (route) => route.fulfill({ json: [] }));
  await mount(<RouteHistoryHarness to="/p/SHIP/settings?item=SHIP-7" />, {
    hooksConfig: { fullWindow: true, route: '/p/SHIP/backlogs/stories' },
  });
  const location = page.getByTestId(routeHistoryIds.location);
  await expect(location).toHaveText('/p/SHIP/backlogs/stories');

  await page.getByTestId(routeHistoryIds.go).click();
  await expect(location).toHaveText('/p/SHIP/settings/general?item=SHIP-7');
  await expect(page.getByTestId(settingsTestIds.tabGeneral)).toHaveAttribute(
    'aria-current',
    'page',
  );
  await expect(page.getByTestId(settingsTestIds.settingsIndex)).toHaveCount(0);

  // The open item's peek is modal over the harness, so Back is sent as the event, as the browser's button would be.
  await page.getByTestId(routeHistoryIds.back).dispatchEvent('click');
  await expect(location).toHaveText('/p/SHIP/backlogs/stories');
});
