import { expect, test } from '@playwright/experimental-ct-react';
import type { ProjectSummaryDto } from '@shiplean/core/api/projects';
import { stubShell } from '../../../pages/screenshots/shellStub';
import { findingsTestIds as ids } from '../../findings/testIds';
import { inspectionMetricsTestIds } from '../../inspectionMetrics/testIds';
import { ShellHarness } from '../ct/ShellHarness';
import { shellTestIds } from '../testIds';

const summary = (findingsEnabled: boolean): ProjectSummaryDto => ({
  id: 'p1',
  key: 'SHIP',
  name: 'Storefront',
  role: 'member',
  memberCount: 5,
  isOnlyAdmin: false,
  meetingsEnabled: false,
  sprintsEnabled: true,
  designEnabled: false,
  designReviewEnabled: false,
  ritualsEnabled: false,
  findingsEnabled,
});

const at = (route: string) => ({ hooksConfig: { fullWindow: true, route } });

test('SideMenu_WhenFindingsIsOff_ShouldNotShowFindings', async ({ mount, page }) => {
  await stubShell(page, { projects: [summary(true)] });
  const on = await mount(<ShellHarness />, at('/p/SHIP/backlogs/stories'));

  const item = page.getByTestId(ids.menuItem);
  await expect(item).toContainText('Findings');
  await expect(item).toHaveAttribute('href', '/p/SHIP/findings');
  await expect(item).not.toHaveAttribute('aria-current', 'page');
  const y = async (testId: string) => (await page.getByTestId(testId).boundingBox())!.y;
  expect(await y(ids.menuItem)).toBeGreaterThan(await y(inspectionMetricsTestIds.menuItem));
  expect(await y(shellTestIds.navWaysOfWorking)).toBeGreaterThan(await y(ids.menuItem));

  await on.unmount();
  await page.unrouteAll();
  await stubShell(page, { projects: [summary(false)] });
  await mount(<ShellHarness />, at('/p/SHIP/backlogs/stories'));

  // The project list has loaded once the button names the project.
  await expect(page.getByTestId(shellTestIds.projectButton)).toContainText('Storefront');
  await expect(page.getByTestId(inspectionMetricsTestIds.menuItem)).toBeVisible();
  await expect(item).toHaveCount(0);
});

test('SideMenu_WhenOnTheFindingsPage_ShouldMarkFindingsActive', async ({ mount, page }) => {
  await stubShell(page, { projects: [summary(true)] });
  await mount(<ShellHarness />, at('/p/SHIP/findings?installation=a.example'));

  await expect(page.getByTestId(ids.menuItem)).toHaveAttribute('aria-current', 'page');
  await expect(page.getByTestId(inspectionMetricsTestIds.menuItem)).not.toHaveAttribute(
    'aria-current',
    'page',
  );
});
