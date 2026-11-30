import { expect, test } from '@playwright/experimental-ct-react';
import { AppRoutes } from '../../../AppRoutes';
import { stubShell } from '../../../pages/screenshots/shellStub';
import { meetingsOnShell } from '../ct/meetingsShell';
import { shotList } from '../ct/shotMeetings';
import { meetingsListTestIds as ids } from '../listTestIds';

// The Meetings list at 390 wide: no sideways scroll, controls and rows at the touch size. Regenerate the baselines with
// scripts/update-page-shots.sh src/features/meetings/list/MeetingsList.phone.spec.tsx.
test('MeetingsListPhone_WhenLoaded_ShouldShowTwoLineCardsWithThreeAvatarsAndOverflow', async ({
  mount,
  page,
}) => {
  await stubShell(page, meetingsOnShell);
  await page.route(/\/api\/projects\/[^/]+\/meetings(\?.*)?$/, (route) =>
    route.fulfill({ contentType: 'application/json', body: JSON.stringify(shotList) }),
  );
  await mount(<AppRoutes />, { hooksConfig: { route: '/p/SHIP/meetings' } });

  await expect(page.getByTestId(ids.head)).toBeHidden();
  const card = page.locator('[data-key="SHIP-168"]');
  await expect(card.getByTestId(ids.rowAttendee).locator('visible=true')).toHaveCount(3);
  await expect(card).toContainText('+2');
  await expect(card.getByTestId(ids.rowDate)).toContainText('Mon 12 Oct · 09:30');
  await expect(card.getByTestId(ids.rowLength)).toBeHidden();
  await expect(page.getByTestId(ids.count)).toBeHidden();
});

test('MeetingsListPhone_WhenAKeptAsTextNameIsPicked_ShouldSendItFromTheFiltersSheet', async ({
  mount,
  page,
}) => {
  await stubShell(page, meetingsOnShell);
  const asked: URLSearchParams[] = [];
  await page.route(/\/api\/projects\/[^/]+\/meetings(\?.*)?$/, (route) => {
    asked.push(new URL(route.request().url()).searchParams);
    return route.fulfill({ json: shotList });
  });
  await mount(<AppRoutes />, { hooksConfig: { route: '/p/SHIP/meetings' } });
  await expect(page.getByTestId(ids.row)).toHaveCount(6);

  await page.getByTestId(ids.filtersButton).click();
  await expect(page.getByTestId(ids.attendeeText)).toHaveAttribute('label', 'Kept as text');
  await page.getByTestId(ids.attendee).selectOption('Matt (Contoso)');

  await expect(page.getByTestId(ids.attendee)).toHaveValue('Matt (Contoso)');
  await expect
    .poll(() => asked.some((params) => params.get('attendee') === 'Matt (Contoso)'))
    .toBe(true);
});

for (const colour of ['light', 'dark'] as const) {
  test(`MeetingsListPhone_WhenOpened_ShouldFitAndMatchItsScreenshot_meetings-list-phone_${colour}`, async ({
    mount,
    page,
  }) => {
    await page.emulateMedia({ colorScheme: colour, reducedMotion: 'reduce' });
    await stubShell(page, meetingsOnShell);
    await page.route(/\/api\/projects\/[^/]+\/meetings(\?.*)?$/, (route) =>
      route.fulfill({
        contentType: 'application/json',
        body: JSON.stringify(
          route.request().url().includes('unlinked=true')
            ? {
                items: shotList.items.filter((i) => i.linkCount === 0),
                total: 2,
                textAttendees: [],
              }
            : shotList,
        ),
      }),
    );
    const screen = await mount(<AppRoutes />, { hooksConfig: { route: '/p/SHIP/meetings' } });
    await expect(page.getByTestId(ids.row)).toHaveCount(6);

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
