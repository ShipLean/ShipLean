import { expect, test } from '@playwright/experimental-ct-react';
import type { ProjectSummaryDto } from '@shiplean/core/api/projects';
import { stubShell } from '../../../pages/screenshots/shellStub';
import { stubRituals } from '../../rituals/ct/stubRituals';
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
  designEnabled: false,
  designReviewEnabled: false,
  ritualsEnabled,
});

test('SideMenu_WhenRitualsOn_ShouldShowRitualsAfterWaysOfWorkingWithTheCount', async ({
  mount,
  page,
}) => {
  await stubShell(page, { projects: [summary(true)] });
  const { requests } = await stubRituals(page, { mark: { count: 2 } });
  await mount(<ShellHarness />, { hooksConfig: { route: '/p/SHIP/backlogs/stories' } });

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
  await mount(<ShellHarness />, { hooksConfig: { route: '/p/SHIP/backlogs/stories' } });

  await expect(page.getByTestId(shellTestIds.navBacklogs)).toBeVisible();
  await expect(page.getByTestId(ids.menuItem)).toHaveCount(0);
  expect(requests).toEqual([]);
});

test('SideMenu_WhenNothingNeedsAttention_ShouldHideTheCount', async ({ mount, page }) => {
  await stubShell(page, { projects: [summary(true)] });
  const { requests } = await stubRituals(page, { mark: { count: 0 } });
  await mount(<ShellHarness />, { hooksConfig: { route: '/p/SHIP/backlogs/stories' } });

  await expect(page.getByTestId(ids.menuItem)).toBeVisible();
  await expect.poll(() => requests.length).toBe(1);
  await expect(page.getByTestId(ids.menuMark)).toHaveCount(0);
});

test('SideMenu_WhenOnARitualPage_ShouldLightRituals', async ({ mount, page }) => {
  await stubShell(page, { projects: [summary(true)] });
  await stubRituals(page);
  await mount(<ShellHarness />, {
    hooksConfig: { route: '/p/SHIP/rituals/0000000f-0000-4000-8001-000000000001/edit' },
  });

  await expect(page.getByTestId(ids.menuItem)).toHaveAttribute('aria-current', 'page');
});
