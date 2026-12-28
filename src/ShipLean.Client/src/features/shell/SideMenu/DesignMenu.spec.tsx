import { expect, test } from '@playwright/experimental-ct-react';
import { designOnShell } from '../../design/ct/designShell';
import { designTestIds as ids } from '../../design/testIds';
import { stubShell } from '../../../pages/screenshots/shellStub';
import { shellTestIds } from '../testIds';
import { ShellHarness } from '../ct/ShellHarness';

test('DesignMenu_WhenProjectHasDesignOn_ShouldShowDesignAfterBoards', async ({ mount, page }) => {
  await stubShell(page, designOnShell);
  await mount(<ShellHarness />, {
    hooksConfig: { fullWindow: true, route: '/p/SHIP/backlogs/stories' },
  });

  const item = page.getByTestId(ids.menuItem);
  await expect(item).toContainText('Design');
  await expect(item).toHaveAttribute('href', '/p/SHIP/design');
  const y = async (testId: string) => (await page.getByTestId(testId).boundingBox())!.y;
  const boards = await y(shellTestIds.navBoards);
  const design = await y(ids.menuItem);
  const sprints = await y(shellTestIds.navSprints);
  expect(design).toBeGreaterThan(boards);
  expect(sprints).toBeGreaterThan(design);
});

test('DesignMenu_WhenOff_ShouldHideIt', async ({ mount, page }) => {
  await stubShell(page);
  await mount(<ShellHarness />, {
    hooksConfig: { fullWindow: true, route: '/p/SHIP/backlogs/stories' },
  });

  await expect(page.getByTestId(shellTestIds.navBacklogs)).toBeVisible();
  await expect(page.getByTestId(ids.menuItem)).toHaveCount(0);
});

test('DesignMenu_OnAMockupsRoute_ShouldShowTheMockupsSubitemActive', async ({ mount, page }) => {
  await stubShell(page, designOnShell);
  await mount(<ShellHarness />, {
    hooksConfig: { fullWindow: true, route: '/p/SHIP/design/mockups' },
  });

  await expect(page.getByTestId(ids.menuItem)).toHaveAttribute('aria-current', 'page');
  const sub = page.getByTestId(ids.navMockups);
  await expect(sub).toHaveText('Mock-ups');
  await expect(sub).toHaveAttribute('aria-current', 'page');
});

test('DesignMenu_OnOverview_ShouldShowThreeItemsAndTheActiveOne', async ({ mount, page }) => {
  await stubShell(page, designOnShell);
  await mount(<ShellHarness />, { hooksConfig: { fullWindow: true, route: '/p/SHIP/design' } });

  await expect(page.getByTestId(ids.navOverview)).toHaveAttribute('aria-current', 'page');
  await expect(page.getByTestId(ids.navTokens)).not.toHaveAttribute('aria-current', 'page');
  await expect(page.getByTestId(ids.navMockups)).not.toHaveAttribute('aria-current', 'page');
  await expect(page.getByTestId(ids.navOverview)).toHaveText('Overview');
  await expect(page.getByTestId(ids.navTokens)).toHaveText('Tokens');
  await expect(page.getByTestId(ids.navMockups)).toHaveText('Mock-ups');
  await expect(page.getByTestId(ids.menuItem)).toHaveAttribute('aria-current', 'page');
});

test('DesignMenu_OnTokens_ShouldMarkTokensActive', async ({ mount, page }) => {
  await stubShell(page, designOnShell);
  await mount(<ShellHarness />, {
    hooksConfig: { fullWindow: true, route: '/p/SHIP/design/tokens' },
  });

  await expect(page.getByTestId(ids.navTokens)).toHaveAttribute('aria-current', 'page');
  await expect(page.getByTestId(ids.navOverview)).not.toHaveAttribute('aria-current', 'page');
});
