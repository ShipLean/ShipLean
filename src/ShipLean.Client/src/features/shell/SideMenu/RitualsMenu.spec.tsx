import { expect, test } from '@playwright/experimental-ct-react';
import type { ProjectSummaryDto } from '@shiplean/core/api/projects';
import { stubShell } from '../../../pages/screenshots/shellStub';
import { stubRituals } from '../../rituals/ct/stubRituals';
import { ritualFixtures } from '../../rituals/fixtures';
import { RitualRunsShellHarness } from '../../rituals/runs/ct/RitualRunsShellHarness';
import { ritualsTestIds as ids } from '../../rituals/testIds';
import { ShellHarness } from '../ct/ShellHarness';
import { shellTestIds } from '../testIds';

const summary = (ritualsEnabled: boolean): ProjectSummaryDto => ({
  id: 'p1',
  key: 'SHIP',
  name: 'Storefront',
  role: 'admin',
  memberCount: 5,
  isOnlyAdmin: false,
  meetingsEnabled: false,
  sprintsEnabled: true,
  designEnabled: false,
  designReviewEnabled: false,
  ritualsEnabled,
  findingsEnabled: false,
});

test('SideMenu_WhenRitualsOn_ShouldShowRitualsAfterWaysOfWorkingWithTheCount', async ({
  mount,
  page,
}) => {
  await stubShell(page, { projects: [summary(true)] });
  const { requests } = await stubRituals(page, { mark: { count: 2 } });
  await mount(<ShellHarness />, {
    hooksConfig: { fullWindow: true, route: '/p/SHIP/backlogs/stories' },
  });

  const item = page.getByTestId(ids.menuItem);
  await expect(item).toContainText('Rituals');
  await expect(item).toHaveAttribute('href', '/p/SHIP/rituals');
  await expect(item.locator('svg')).toHaveCount(1);
  await expect(page.getByTestId(ids.menuMark)).toHaveText('2');
  expect(requests.map((r) => `${r.method} ${r.url}`)).toEqual([
    'GET /api/projects/p1/rituals/mark',
  ]);

  const y = async (testId: string) => (await page.getByTestId(testId).boundingBox())!.y;
  expect(await y(ids.menuItem)).toBeGreaterThan(await y(shellTestIds.navWaysOfWorking));
  expect(await y(shellTestIds.navJiraImport)).toBeGreaterThan(await y(ids.menuItem));
});

test('SideMenu_WhenRitualsOff_ShouldNotShowRitualsOrReadTheMark', async ({ mount, page }) => {
  await stubShell(page, { projects: [summary(false)] });
  const { requests } = await stubRituals(page);
  await mount(<ShellHarness />, {
    hooksConfig: { fullWindow: true, route: '/p/SHIP/backlogs/stories' },
  });

  await expect(page.getByTestId(shellTestIds.navBacklogs)).toBeVisible();
  await expect(page.getByTestId(ids.menuItem)).toHaveCount(0);
  expect(requests).toEqual([]);
});

test('SideMenu_WhenNothingNeedsAttention_ShouldHideTheCount', async ({ mount, page }) => {
  await stubShell(page, { projects: [summary(true)] });
  const { requests } = await stubRituals(page, { mark: { count: 0 } });
  await mount(<ShellHarness />, {
    hooksConfig: { fullWindow: true, route: '/p/SHIP/backlogs/stories' },
  });

  await expect(page.getByTestId(ids.menuItem)).toBeVisible();
  await expect.poll(() => requests.length).toBe(1);
  await expect(page.getByTestId(ids.menuMark)).toHaveCount(0);
});

test('SideMenu_WhenOnARitualPage_ShouldLightRituals', async ({ mount, page }) => {
  await stubShell(page, { projects: [summary(true)] });
  await stubRituals(page);
  await mount(<ShellHarness />, {
    hooksConfig: {
      fullWindow: true,
      route: '/p/SHIP/rituals/0000000f-0000-4000-8001-000000000001/edit',
    },
  });

  await expect(page.getByTestId(ids.menuItem)).toHaveAttribute('aria-current', 'page');
});

test('SideMenu_WhenAnAdminOpensAFailedRun_ShouldReadTheMarkAgainAndShowTheLowerNumber', async ({
  mount,
  page,
}) => {
  await stubShell(page, { projects: [summary(true)] });
  await stubRituals(page);
  const sent: string[] = [];
  page.on('request', (request) => {
    sent.push(
      `${request.method()} ${request
        .url()
        .split('?')[0]
        .replace(/^https?:\/\/[^/]+/, '')}`,
    );
  });
  // The mark counts the rituals with an unseen failed run: the server lowers it once it has taken `seen`.
  let count = 2;
  page.on('request', (request) => {
    if (request.method() === 'POST' && request.url().endsWith('/seen')) count = 1;
  });
  await page.route(/\/rituals\/mark$/, (route) => route.fulfill({ json: { count } }));
  const failed = ritualFixtures.runs.runs.findIndex((run) => run.state === 'failed');
  await mount(<RitualRunsShellHarness />, {
    hooksConfig: { fullWindow: true, route: `/p/SHIP/rituals/${ritualFixtures.ritual.id}` },
  });
  await expect(page.getByTestId(ids.menuMark)).toHaveText('2');

  await page.getByTestId(ids.runRow).nth(failed).click();

  await expect(page.getByTestId(ids.menuMark)).toHaveText('1');
  expect(sent.filter((line) => line.startsWith('POST') && line.endsWith('/seen'))).toHaveLength(1);
  // Once when the menu mounted, once more after `seen` succeeded.
  expect(sent.filter((line) => line.endsWith('/rituals/mark'))).toHaveLength(2);
});
