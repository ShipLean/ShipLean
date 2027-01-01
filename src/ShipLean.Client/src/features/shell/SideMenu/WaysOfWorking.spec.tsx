import { expect, test } from '@playwright/experimental-ct-react';
import { stubShell } from '../../../pages/screenshots/shellStub';
import { realtimeTestIds } from '../../realtime/testIds';
import { stubHub } from '../../retros/ct/retroFixtures';
import { inspectionMetricsTestIds } from '../../inspectionMetrics/testIds';
import { RetryingShellHarness } from '../ct/RetryingShellHarness';
import { ShellHarness } from '../ct/ShellHarness';
import { shellTestIds as ids } from '../testIds';

// SHIP-2280 D2, D10: Ways of working is a side-menu section of its own, under Inspection and above Jira import.
test('SideMenu_WhenProject_ShouldShowWaysOfWorkingBetweenInspectionAndJiraImport', async ({
  mount,
  page,
}) => {
  await stubShell(page);
  await mount(<ShellHarness />, {
    hooksConfig: { fullWindow: true, route: '/p/SHIP/ways-of-working' },
  });

  const menu = page.getByTestId(ids.sideMenu);
  const item = menu.getByTestId(ids.navWaysOfWorking);
  await expect(item).toHaveText('✎Ways of working');
  await expect(item).toHaveAttribute('href', '/p/SHIP/ways-of-working');
  await expect(item).toHaveAttribute('aria-current', 'page');
  await expect(menu.getByTestId(inspectionMetricsTestIds.menuItem)).not.toHaveAttribute(
    'aria-current',
  );

  const sections = menu.locator(
    [inspectionMetricsTestIds.menuItem, ids.navWaysOfWorking, ids.navJiraImport, ids.navSettings]
      .map((id) => `[data-testid="${id}"]`)
      .join(','),
  );
  await expect(sections).toHaveCount(4);
  const order = await sections.evaluateAll((els) =>
    els.map((el) => el.getAttribute('data-testid')),
  );
  expect(order).toEqual([
    inspectionMetricsTestIds.menuItem,
    ids.navWaysOfWorking,
    ids.navJiraImport,
    ids.navSettings,
  ]);
});

test('SideMenu_WhenOnAnotherSection_ShouldNotLightWaysOfWorking', async ({ mount, page }) => {
  await stubShell(page);
  await mount(<ShellHarness />, { hooksConfig: { fullWindow: true, route: '/p/SHIP/import' } });

  await expect(page.getByTestId(ids.navJiraImport)).toHaveAttribute('aria-current', 'page');
  await expect(page.getByTestId(ids.navWaysOfWorking)).toBeVisible();
  await expect(page.getByTestId(ids.navWaysOfWorking)).not.toHaveAttribute('aria-current');
});

// SHIP-3213: admins see how many customised prompts have a ShipLean update.
type Page = Parameters<typeof stubShell>[0];

async function stubMark(page: Page, count: number) {
  const requests: string[] = [];
  page.on('request', (request) => {
    const path = new URL(request.url()).pathname;
    if (path.endsWith('/prompts/mark')) requests.push(`${request.method()} ${path}`);
  });
  await page.route('**/api/projects/p1/prompts/mark', (route) =>
    route.fulfill({ json: { count } }),
  );
  return requests;
}

const AT_BACKLOG = { hooksConfig: { fullWindow: true, route: '/p/SHIP/backlogs/stories' } };

test('SideMenu_WhenPromptsWaiting_ShouldShowTheCountWithItsWords', async ({ mount, page }) => {
  await stubShell(page);
  const requests = await stubMark(page, 2);
  await mount(<ShellHarness />, AT_BACKLOG);

  const item = page.getByTestId(ids.navWaysOfWorking);
  const mark = item.getByTestId(ids.navWaysOfWorkingMark);
  await expect(mark).toHaveText('2');
  await expect(mark).toHaveRole('img');
  await expect(mark).toHaveAccessibleName('2 prompts have a ShipLean update');
  await expect(item).toHaveAttribute('title', '2 prompts have a ShipLean update');
  // The words are heard once: in the link's name, not again as its description.
  await expect(item).toHaveAccessibleName('Ways of working 2 prompts have a ShipLean update');
  await expect(item).toHaveAccessibleDescription('');
  expect(requests).toEqual(['GET /api/projects/p1/prompts/mark']);
});

test('SideMenu_WhenOnePromptWaiting_ShouldSayPromptHas', async ({ mount, page }) => {
  await stubShell(page);
  await stubMark(page, 1);
  await mount(<ShellHarness />, AT_BACKLOG);

  const item = page.getByTestId(ids.navWaysOfWorking);
  const mark = item.getByTestId(ids.navWaysOfWorkingMark);
  await expect(mark).toHaveText('1');
  await expect(mark).toHaveAccessibleName('1 prompt has a ShipLean update');
  await expect(item).toHaveAttribute('title', '1 prompt has a ShipLean update');
});

test('SideMenu_WhenNothingWaiting_ShouldShowNoDot', async ({ mount, page }) => {
  await stubShell(page);
  const requests = await stubMark(page, 0);
  const answered = page.waitForResponse('**/api/projects/p1/prompts/mark');
  await mount(<ShellHarness />, AT_BACKLOG);
  await (await answered).finished();

  // A click and the page it opens come after the answer is drawn.
  const item = page.getByTestId(ids.navWaysOfWorking);
  await item.click();
  await expect(item).toHaveAttribute('aria-current', 'page');
  expect(requests).toHaveLength(1);
  await expect(page.getByTestId(ids.navWaysOfWorkingMark)).toHaveCount(0);
  await expect(item).not.toHaveAttribute('title');
});

test('SideMenu_WhenMember_ShouldNotReadTheMark', async ({ mount, page }) => {
  await stubShell(page, { project: { role: 'member' } });
  const requests = await stubMark(page, 2);
  await mount(<ShellHarness />, AT_BACKLOG);

  // The project, and so the caller's role, has loaded once its name shows; the click gives a read time to be sent.
  await expect(page.getByTestId(ids.projectButton)).toContainText('Storefront');
  const item = page.getByTestId(ids.navWaysOfWorking);
  await item.click();
  await expect(item).toHaveAttribute('aria-current', 'page');
  expect(requests).toEqual([]);
  await expect(page.getByTestId(ids.navWaysOfWorkingMark)).toHaveCount(0);
});

test('SideMenu_WhenTheMarkReadFails_ShouldShowNoDotAndAskOnce', async ({ mount, page }) => {
  await stubShell(page);
  const requests = await stubMark(page, 0);
  await page.route('**/api/projects/p1/prompts/mark', (route) =>
    route.fulfill({ status: 500, json: { error: 'Broken.', code: 'internal_error' } }),
  );
  await mount(<RetryingShellHarness />, AT_BACKLOG);
  await expect.poll(() => requests.length).toBeGreaterThan(0);

  // The menu still works; a retry would be sent before the click's page has opened.
  const item = page.getByTestId(ids.navWaysOfWorking);
  await item.click();
  await expect(item).toHaveAttribute('aria-current', 'page');
  await expect(item).not.toHaveAttribute('title');
  await expect(page.getByTestId(ids.navWaysOfWorkingMark)).toHaveCount(0);
  expect(requests).toHaveLength(1);
});

test('SideMenu_WhenAnAdminIsMadeAMember_ShouldDropTheCount', async ({ mount, page }) => {
  await stubShell(page);
  await stubMark(page, 2);
  let role = 'admin';
  await page.route('**/api/projects', (route) =>
    route.fulfill({ json: [{ id: 'p1', key: 'SHIP', name: 'Storefront', role }] }),
  );
  const hub = await stubHub(page);
  await mount(<ShellHarness />, AT_BACKLOG);
  await expect(page.getByTestId(ids.navWaysOfWorkingMark)).toHaveText('2');
  // An event sent before the hub is joined is lost.
  await expect(page.getByTestId(realtimeTestIds.liveDot)).toHaveAttribute('data-state', 'live');

  role = 'member';
  await hub.push({ type: 'projectChanged', projectId: 'p1' });

  await expect(page.getByTestId(ids.navWaysOfWorkingMark)).toHaveCount(0);
  await expect(page.getByTestId(ids.navWaysOfWorking)).not.toHaveAttribute('title');
});
