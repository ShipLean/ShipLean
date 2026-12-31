import { expect, test } from '@playwright/experimental-ct-react';
import { AppRoutes } from '../../../AppRoutes';
import { projectDto } from '../../../pages/pagesFixtures';
import { routePath, type RouteId } from '../../../routes';
import { pagesTestIds } from '../../pages/testIds';
import { RouteHistoryHarness } from '../../../pages/ct/RouteHistoryHarness';
import { routeHistoryIds } from '../../../pages/ct/routeHistoryIds';
import { quickSearchTestIds } from '../../quickSearch/testIds';
import { realtimeTestIds } from '../../realtime/testIds';
import { stubHub } from '../../retros/ct/retroFixtures';
import { shellHarnessIds as harness } from '../ct/harnessIds';
import { ShellHarness } from '../ct/ShellHarness';
import { shellProjects, stubShell, stubSprintsOff } from '../shellFixtures';
import { shellTestIds as ids } from '../testIds';

// The shell with the project's sprints setting off (SHIP-810): the menu, the sprint screens' addresses, the crumbs and
// quick search. The last tests of each pair hold the sprints-on side.

type Page = Parameters<typeof stubShell>[0];

// The routed pages also read the project by its key, which the shell's stubs answer with not_found.
async function stubProject(page: Page) {
  await page.route('**/api/projects/by-key/SHIP', (route) =>
    route.fulfill({
      status: 200,
      contentType: 'application/json',
      body: JSON.stringify(projectDto('SHIP')),
    }),
  );
}

async function stubSprintless(page: Page) {
  await stubShell(page);
  await stubSprintsOff(page);
  await stubProject(page);
}

const at = (route: string) => ({ hooksConfig: { fullWindow: true, route } });
const backlog = '/p/SHIP/backlogs/stories';

test('SideMenu_WhenSprintsOff_ShouldShowTaskBoardsInPlaceOfSprints', async ({ mount, page }) => {
  await stubSprintless(page);
  await mount(<ShellHarness />, at(backlog));

  const item = page.getByTestId(ids.navTaskBoards);
  await expect(item).toContainText('Task boards');
  await expect(item).toHaveAttribute('href', '/p/SHIP/task-boards');
  await expect(page.getByTestId(ids.navSprints)).toHaveCount(0);
  await expect(page.getByTestId(ids.navCurrentSprint)).toHaveCount(0);
  await expect(page.getByTestId(ids.navAllSprints)).toHaveCount(0);

  const y = async (testId: string) => (await page.getByTestId(testId).boundingBox())!.y;
  expect(await y(ids.navTaskBoards)).toBeGreaterThan(await y(ids.navBoards));
  expect(await y(ids.navRetrospectives)).toBeGreaterThan(await y(ids.navTaskBoards));

  await page.getByTestId(ids.navBoards).click();
  await expect(page.getByTestId(ids.navLevel)).toHaveText(['Epics', 'Features', 'Stories']);
});

test('SideMenu_WhenSprintsOn_ShouldBeUnchanged', async ({ mount, page }) => {
  await stubShell(page);
  await mount(<ShellHarness />, at('/p/SHIP/sprints'));

  await expect(page.getByTestId(ids.navSprints)).toHaveAttribute('aria-current', 'page');
  await expect(page.getByTestId(ids.navCurrentSprint)).toContainText('Sprint 24');
  await expect(page.getByTestId(ids.navAllSprints)).toBeVisible();
  await expect(page.getByTestId(ids.navTaskBoards)).toHaveCount(0);
});

const BOARDS = [
  ['/p/SHIP/task-boards', ids.navTaskBoards],
  ['/p/SHIP/task-boards/none', ids.navTaskBoards],
  ['/p/SHIP/items/SHIP-101/board', ids.navTaskBoards],
  ['/p/SHIP/items/SHIP-101/demo', ids.navBacklogs],
  ['/p/SHIP/items/SHIP-101/timeline', ids.navBacklogs],
] as const;

for (const [route, lit] of BOARDS) {
  test(`SideMenu_WhenSprintsOff_ShouldLightTheSectionOf_${route}`, async ({ mount, page }) => {
    await stubSprintless(page);
    await mount(<ShellHarness />, at(route));

    await expect(page.getByTestId(ids.navTaskBoards)).toBeVisible();
    await expect(page.getByTestId(lit)).toHaveAttribute('aria-current', 'page');
    const other = lit === ids.navTaskBoards ? ids.navBacklogs : ids.navTaskBoards;
    await expect(page.getByTestId(other)).not.toHaveAttribute('aria-current', 'page');
    // Only Backlogs has sub-pages of the two.
    await expect(page.getByTestId(ids.navLevel)).toHaveCount(lit === ids.navBacklogs ? 3 : 0);
  });
}

test('SideMenu_WhenSprintsOnAndOnAFeatureBoard_ShouldLightBacklogs', async ({ mount, page }) => {
  await stubShell(page);
  await mount(<ShellHarness />, at('/p/SHIP/items/SHIP-101/board'));

  await expect(page.getByTestId(ids.navBacklogs)).toHaveAttribute('aria-current', 'page');
  await expect(page.getByTestId(ids.navLevel)).toHaveCount(3);
});

// An admin unticking the box elsewhere reaches this tab as projectChanged; ticking it again the same way.
test('SideMenu_WhenSprintsSettingChangesInAnotherTab_ShouldFollowWithoutReload', async ({
  mount,
  page,
}) => {
  await stubShell(page);
  let sprintsEnabled = true;
  await page.route('**/api/projects', (route) =>
    route.fulfill({
      status: 200,
      contentType: 'application/json',
      body: JSON.stringify([{ ...shellProjects[0], sprintsEnabled }]),
    }),
  );
  await page.route('**/api/projects/by-key/SHIP', (route) =>
    route.fulfill({
      status: 200,
      contentType: 'application/json',
      body: JSON.stringify(shellProjects[0]),
    }),
  );
  const hub = await stubHub(page);
  await mount(<ShellHarness />, at(backlog));
  await expect(page.getByTestId(ids.navSprints)).toBeVisible();
  // An event sent before the hub is joined is lost.
  await expect(page.getByTestId(realtimeTestIds.liveDot)).toHaveAttribute('data-state', 'live');

  sprintsEnabled = false;
  await hub.push({ type: 'projectChanged', projectId: shellProjects[0].id });
  await expect(page.getByTestId(ids.navTaskBoards)).toBeVisible();
  await expect(page.getByTestId(ids.navSprints)).toHaveCount(0);

  sprintsEnabled = true;
  await hub.push({ type: 'projectChanged', projectId: shellProjects[0].id });
  await expect(page.getByTestId(ids.navSprints)).toBeVisible();
  await expect(page.getByTestId(ids.navTaskBoards)).toHaveCount(0);
});

const SPRINT_SCREENS: readonly RouteId[] = [
  'sprints',
  'sprintBacklog',
  'taskboard',
  'capacity',
  'sprintRetro',
  'sprintDemo',
];

for (const id of SPRINT_SCREENS) {
  test(`SprintRoute_WhenSprintsOff_ShouldRedirectToTaskBoards_${id}`, async ({ mount, page }) => {
    await stubSprintless(page);
    const route = routePath(id, { key: 'SHIP', sprintId: 'sprint-24' } as never);
    await mount(<AppRoutes />, at(route));

    await expect(page.getByTestId(pagesTestIds.taskBoardsPage)).toBeVisible();
    await expect(page.getByTestId(ids.crumb)).toHaveText(['SHIP', 'Task boards']);
  });
}

// A link to a sprint screen can carry an item open over it; and Back must not land on the screen that redirected.
test('SprintRoute_WhenSprintsOff_ShouldReplaceTheAddressAndKeepTheOpenItem', async ({
  mount,
  page,
}) => {
  await stubSprintless(page);
  // Never answered: the item modal stays loading over the page instead of closing on an item it cannot read.
  await page.route('**/work-items/by-key/SHIP-5*', () => {});
  await mount(
    <RouteHistoryHarness to="/p/SHIP/sprints/sprint-24/taskboard?item=SHIP-5" />,
    at(backlog),
  );
  await expect(page.getByTestId(ids.navTaskBoards)).toBeVisible();
  await page.getByTestId(routeHistoryIds.go).click();

  const location = page.getByTestId(routeHistoryIds.location);
  await expect(location).toHaveText('/p/SHIP/task-boards?item=SHIP-5');
  await page.getByTestId(routeHistoryIds.back).dispatchEvent('click');
  await expect(location).toHaveText(backlog);
});

test('SprintRoute_WhenProjectsStillLoading_ShouldShowNoSprintScreen', async ({ mount, page }) => {
  await stubSprintless(page);
  let answer = () => {};
  const held = new Promise<void>((resolve) => (answer = resolve));
  await page.route('**/api/projects', async (route) => {
    await held;
    await route.fallback();
  });
  const asked = page.waitForRequest('**/api/projects');
  await mount(<AppRoutes />, at('/p/SHIP/sprints'));
  await asked;

  // The shell is up, so the route table has drawn what it will draw while loading.
  await expect(page.getByTestId(ids.sideMenu)).toBeVisible();
  await expect(page.getByTestId(pagesTestIds.sprintsPage)).toHaveCount(0);
  await expect(page.getByTestId(pagesTestIds.taskBoardsPage)).toHaveCount(0);

  answer();
  await expect(page.getByTestId(pagesTestIds.taskBoardsPage)).toBeVisible();
});

test('SprintRoute_WhenSprintsOn_ShouldOpenTheSprintScreen', async ({ mount, page }) => {
  await stubShell(page);
  await stubProject(page);
  await mount(<AppRoutes />, at('/p/SHIP/sprints'));

  await expect(page.getByTestId(pagesTestIds.sprintsPage)).toBeVisible();
});

test('StoriesBoardRoute_WhenSprintsOff_ShouldStillOpenIt', async ({ mount, page }) => {
  await stubSprintless(page);
  await mount(<AppRoutes />, at('/p/SHIP/boards/stories'));

  // The redirect of a sprint screen waits for the projects, so wait for them before saying none happened.
  await expect(page.getByTestId(ids.navTaskBoards)).toBeVisible();
  await expect(page.getByTestId(pagesTestIds.boardPage)).toBeVisible();
  await expect(page.getByTestId(ids.crumb)).toHaveText(['SHIP', 'Boards', 'Stories']);
});

test('Crumbs_WhenFeatureDemoIsOpen_ShouldSayDemoUnderBacklogs', async ({ mount, page }) => {
  await stubSprintless(page);
  await mount(<ShellHarness />, at('/p/SHIP/items/SHIP-101/demo'));

  await expect(page.getByTestId(ids.navTaskBoards)).toBeVisible();
  await expect(page.getByTestId(ids.crumb)).toHaveText(['SHIP', 'Backlogs', 'SHIP-101', 'Demo']);
});

test('Crumbs_WhenSprintsOffOnAFeatureBoard_ShouldSayTaskBoards', async ({ mount, page }) => {
  await stubSprintless(page);
  await mount(<ShellHarness />, at('/p/SHIP/items/SHIP-101/board'));

  await expect(page.getByTestId(ids.crumb)).toHaveText([
    'SHIP',
    'Task boards',
    'SHIP-101',
    'Feature board',
  ]);
});

test('Crumbs_WhenSprintsOnOnAFeatureBoard_ShouldSayBacklogs', async ({ mount, page }) => {
  await stubShell(page);
  await mount(<ShellHarness />, at('/p/SHIP/items/SHIP-101/board'));

  await expect(page.getByTestId(ids.navSprints)).toBeVisible();
  await expect(page.getByTestId(ids.crumb)).toHaveText([
    'SHIP',
    'Backlogs',
    'SHIP-101',
    'Feature board',
  ]);
});

test('QuickSearch_WhenSprintsOff_ShouldOfferNoGoToSprintsAction', async ({ mount, page }) => {
  await stubSprintless(page);
  await mount(<ShellHarness />, at(backlog));
  await expect(page.getByTestId(ids.navTaskBoards)).toBeVisible();
  await page.getByTestId(ids.searchButton).click();

  const option = page.getByTestId(quickSearchTestIds.option);
  await expect(option.filter({ hasText: 'Go to Boards' })).toHaveCount(1);
  await expect(option.filter({ hasText: 'Go to Sprints' })).toHaveCount(0);
  await expect(page.getByTestId(harness.location)).toHaveText(backlog);
});

// The two things the helpers below need of a Playwright page, beyond what the stubs use.
interface HeldPage {
  route(url: string, handler: (route: { fallback(): Promise<void> }) => Promise<void>): unknown;
}
interface ScriptedPage {
  evaluate(script: (value: string) => void, value: string): Promise<unknown>;
}

// The list is held, so only what this browser remembers can answer.
async function holdProjects(page: HeldPage) {
  let answer = () => {};
  const held = new Promise<void>((resolve) => (answer = resolve));
  await page.route('**/api/projects', async (route) => {
    await held;
    await route.fallback();
  });
  return () => answer();
}

const remember = (page: ScriptedPage, value: string) =>
  page.evaluate((stored: string) => localStorage.setItem('shiplean.sprints.SHIP', stored), value);

test('SideMenu_WhenSprintsRememberedOff_ShouldShowTaskBoardsWhileProjectsLoad', async ({
  mount,
  page,
}) => {
  await stubSprintless(page);
  await holdProjects(page);
  await remember(page, 'off');
  await mount(<ShellHarness />, at('/p/SHIP/items/SHIP-101/board'));

  await expect(page.getByTestId(ids.navTaskBoards)).toHaveAttribute('aria-current', 'page');
  await expect(page.getByTestId(ids.navSprints)).toHaveCount(0);
  await expect(page.getByTestId(ids.navLevel)).toHaveCount(0);
});

test('SprintRoute_WhenRememberedOffButListSaysOn_ShouldOpenTheSprintScreen', async ({
  mount,
  page,
}) => {
  await stubShell(page);
  await stubProject(page);
  const answer = await holdProjects(page);
  await remember(page, 'off');
  await mount(<AppRoutes />, at('/p/SHIP/sprints'));
  // The menu has drawn from what is remembered, so the route has had its chance to redirect.
  await expect(page.getByTestId(ids.navTaskBoards)).toBeVisible();
  await expect(page.getByTestId(pagesTestIds.taskBoardsPage)).toHaveCount(0);

  answer();
  await expect(page.getByTestId(pagesTestIds.sprintsPage)).toBeVisible();
});

test('SprintRoute_WhenSprintsRememberedOn_ShouldOpenWhileProjectsLoad', async ({ mount, page }) => {
  await stubShell(page);
  await stubProject(page);
  await holdProjects(page);
  await remember(page, 'on');
  await mount(<AppRoutes />, at('/p/SHIP/sprints'));

  await expect(page.getByTestId(pagesTestIds.sprintsPage)).toBeVisible();
});

test('SprintRoute_WhenRememberedOnButListSaysOff_ShouldRedirect', async ({ mount, page }) => {
  await stubSprintless(page);
  const answer = await holdProjects(page);
  await remember(page, 'on');
  await mount(<AppRoutes />, at('/p/SHIP/sprints'));
  await expect(page.getByTestId(pagesTestIds.sprintsPage)).toBeVisible();

  answer();
  await expect(page.getByTestId(pagesTestIds.taskBoardsPage)).toBeVisible();
  await expect(page.getByTestId(pagesTestIds.sprintsPage)).toHaveCount(0);
});

const SWITCHES = [
  [false, '/p/SHIP/task-boards', '/p/PAY/sprints'],
  [true, '/p/SHIP/sprints/sprint-24/taskboard', '/p/PAY/task-boards'],
] as const;

for (const [fromOn, from, to] of SWITCHES) {
  test(`ProjectPicker_WhenPickedProjectDiffersOnSprints_ShouldOpenItsOwnScreen_${from}`, async ({
    mount,
    page,
  }) => {
    await stubShell(page);
    await page.route('**/api/projects', (route) =>
      route.fulfill({
        status: 200,
        contentType: 'application/json',
        body: JSON.stringify([
          { ...shellProjects[0], sprintsEnabled: fromOn },
          { ...shellProjects[1], sprintsEnabled: !fromOn },
        ]),
      }),
    );
    await mount(<ShellHarness />, at(from));
    await page.getByTestId(ids.projectButton).click();
    await page.getByTestId(ids.pickerOption).filter({ hasText: 'Payments' }).click();

    await expect(page.getByTestId(harness.location)).toHaveText(to);
  });
}
