import { expect, test } from '@playwright/experimental-ct-react';
import listFixture from '../../../../../ShipLean.TestSupport/DtoFixtures/meetings/meeting-list.json' with { type: 'json' };
import { AppRoutes } from '../../../AppRoutes';
import { stubShell } from '../../../pages/screenshots/shellStub';
import { meetingsListTestIds as ids } from '../listTestIds';

// The Meetings list at 390 wide: no sideways scroll, controls and rows at the touch size. Regenerate the baselines with
// scripts/update-page-shots.sh src/features/meetings/list/MeetingsList.phone.spec.tsx.
for (const colour of ['light', 'dark'] as const) {
  test(`MeetingsListPhone_WhenOpened_ShouldFitAndMatchItsScreenshot_meetings-list-phone_${colour}`, async ({
    mount,
    page,
  }) => {
    await page.emulateMedia({ colorScheme: colour, reducedMotion: 'reduce' });
    await stubShell(page);
    await page.route(/\/api\/projects\/[^/]+\/meetings(\?.*)?$/, (route) =>
      route.fulfill({ contentType: 'application/json', body: JSON.stringify(listFixture) }),
    );
    const screen = await mount(<AppRoutes />, { hooksConfig: { route: '/p/SHIP/meetings' } });
    await expect(page.getByTestId(ids.row)).toHaveCount(2);

    await expect(page.getByTestId(ids.dateFilters)).toBeHidden();
    await page.getByTestId(ids.filtersButton).click();
    await expect(page.getByTestId(ids.dateFilters)).toBeVisible();
    for (const id of [ids.from, ids.to, ids.attendee, ids.all, ids.unlinked, ids.filtersButton]) {
      expect((await page.getByTestId(id).boundingBox())?.height).toBeGreaterThanOrEqual(32);
    }
    await page.getByTestId(ids.filtersButton).click();
    const wide = await page.evaluate(
      () => document.documentElement.scrollWidth > document.documentElement.clientWidth,
    );
    expect(wide).toBe(false);
    for (const row of await page.getByTestId(ids.row).all()) {
      expect((await row.boundingBox())?.height).toBeGreaterThanOrEqual(32);
    }
    await expect(screen).toHaveScreenshot(`meetings-list-phone.${colour}.png`, {
      animations: 'disabled',
    });
  });
}
