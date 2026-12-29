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

const longState = {
  id: 's-waiting',
  name: 'Waiting for customer feedback',
  category: 'inProgress' as const,
};

test('ItemPage_WhenTheStateNameIsLongOnAPhone_ShouldShowTheLockInTheField', async ({
  mount,
  page,
}) => {
  await stubApi(page, { ...story, state: longState, stateLock });
  await page.route('**/api/projects/p1/states', (route) =>
    route.fulfill({
      status: 200,
      contentType: 'application/json',
      body: JSON.stringify([{ ...longState, type: 'story', order: 1, itemCount: 1 }]),
    }),
  );
  const screen = await mount(<WorkItemFormHarness itemKey="SHIP-141" />, {
    hooksConfig: { route: '/p/SHIP/items/SHIP-141' },
  });
  const button = screen.getByTestId(ids.stateButton);
  await expect(button).toContainText(longState.name);

  const box = (await button.boundingBox())!;
  const icon = (await button.getByTestId(componentTestIds.stateLockIcon).boundingBox())!;

  expect(icon.x).toBeGreaterThanOrEqual(box.x);
  expect(icon.x + icon.width).toBeLessThanOrEqual(box.x + box.width);
});

for (const width of [390, 768]) {
  test(`ItemPage_WhenTheStateFieldHasANote_ShouldStretchTheTileBesideIt at ${width}px`, async ({
    mount,
    page,
  }) => {
    await page.setViewportSize({ width, height: 844 });
    await stubApi(page, story, () => ({
      status: 409,
      body: {
        error: 'Release notes and changelog agent has been working on SHIP-141 since 14:02.',
        code: 'state_locked',
      },
    }));
    const screen = await mount(<WorkItemFormHarness itemKey="SHIP-141" />, {
      hooksConfig: { route: '/p/SHIP/items/SHIP-141' },
    });
    await screen.getByTestId(ids.stateButton).tap();
    await page.getByTestId(componentTestIds.stateMenuOption).filter({ hasText: 'New' }).tap();
    await page.keyboard.press('Control+s');
    await expect(screen.getByTestId(ids.stateNote)).toBeVisible();

    const fields = screen.getByTestId(ids.fields);
    const state = (await fields.locator('[data-field="state"]').boundingBox())!;
    const assignee = (await fields.locator('[data-field="assignee"]').boundingBox())!;

    expect(assignee.y).toBe(state.y);
    expect(assignee.height).toBe(state.height);
  });
}
