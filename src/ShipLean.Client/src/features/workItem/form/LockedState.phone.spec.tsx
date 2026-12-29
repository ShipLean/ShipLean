import { expect, test } from '@playwright/experimental-ct-react';
import { componentTestIds } from '../../../components/testIds';
import { stateLock, story } from '../ct/fixtures';
import { stubApi } from '../ct/stubApi';
import { WorkItemFormHarness } from '../ct/WorkItemFormHarness';
import { workItemTestIds as ids } from '../testIds';

// The locked item page on the CT phone project (390×844).

test('ItemPage_WhenLockedOnAPhone_ShouldShowTheNoteInTheSheet', async ({ mount, page }) => {
  await stubApi(page, { ...story, stateLock });
  const screen = await mount(<WorkItemFormHarness itemKey="SHIP-141" />, {
    hooksConfig: { route: '/p/SHIP/items/SHIP-141' },
  });
  const button = screen.getByTestId(ids.stateButton);
  await expect(button.getByTestId(componentTestIds.stateLockIcon)).toBeVisible();
  await expect(screen.getByTestId(componentTestIds.stateLockBar)).toBeVisible();

  await button.tap();

  await expect(page.getByTestId(componentTestIds.stateMenuLockedNote)).toHaveText(
    'Locked while Claude works. Stop the agent to move it yourself.',
  );
  const option = page.getByTestId(componentTestIds.stateMenuOption).filter({ hasText: 'New' });
  await expect(option).toHaveAttribute('aria-disabled', 'true');
  await option.tap({ force: true });
  await expect(button).toContainText('Active');
  await expect(button).not.toContainText('New');
  expect(await page.evaluate(() => document.documentElement.scrollWidth)).toBe(390);
});
