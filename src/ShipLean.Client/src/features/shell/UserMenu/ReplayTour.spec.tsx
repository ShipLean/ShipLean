import { expect, test } from '@playwright/experimental-ct-react';
import type { Page } from 'playwright';
import { stubInstance } from '../../auth/authFixtures';
import { tourHarnessIds as harness } from '../../tours/ct/harnessIds';
import { TourHarness } from '../../tours/ct/TourHarness';
import { stubTours } from '../../tours/tourFixtures';
import { meDto, stubShell } from '../shellFixtures';
import { shellTestIds as ids } from '../testIds';

const stories = '/p/SHIP/backlogs/stories';

async function stubs(page: Page, isInstanceAdmin = false) {
  // With a zone set, the shell has none to store.
  const me = meDto({
    isInstanceAdmin,
    timeZone: 'Asia/Bangkok',
    timeZoneLabel: 'Asia/Bangkok (UTC+07:00)',
  });
  await stubShell(page, { me });
  // The user menu reads it; stubShell leaves it out.
  await stubInstance(page);
  await stubTours(page, { me });
}

test('ReplayTour_WhenScreenHasTours_ShouldShowInUserMenu', async ({ mount, page }) => {
  await stubs(page);
  await mount(<TourHarness />, { hooksConfig: { fullWindow: true, route: stories } });

  await page.getByTestId(ids.userButton).click();

  await expect(page.getByTestId(ids.userMenuReplayTour)).toBeVisible();
  await expect(page.getByTestId(ids.userMenuReplayTour)).toHaveText('Replay tour');
});

test('ReplayTour_WhenScreenHasNoTours_ShouldBeHidden', async ({ mount, page }) => {
  await stubs(page);
  await mount(<TourHarness />, {
    hooksConfig: { fullWindow: true, route: '/p/SHIP/sprints' },
  });

  await page.getByTestId(ids.userButton).click();

  await expect(page.getByTestId(ids.userMenuProfile)).toBeVisible();
  await expect(page.getByTestId(ids.userMenuReplayTour)).toHaveCount(0);
});

test('ReplayTour_WhenChosen_ShouldRequestReplayAndClose', async ({ mount, page }) => {
  await stubs(page);
  await mount(<TourHarness />, { hooksConfig: { fullWindow: true, route: stories } });
  await expect(page.getByTestId(harness.replays)).toHaveText('0');
  await page.getByTestId(ids.userButton).click();

  await page.getByTestId(ids.userMenuReplayTour).click();

  await expect(page.getByTestId(harness.replays)).toHaveText('1');
  await expect(page.getByTestId(ids.userMenu)).toHaveCount(0);
});

test('ReplayTour_WhenArrowKeys_ShouldReachTheItem', async ({ mount, page }) => {
  // An instance admin, so there is an item after it too.
  await stubs(page, true);
  await mount(<TourHarness />, { hooksConfig: { fullWindow: true, route: stories } });
  await page.getByTestId(ids.userButton).click();
  await expect(page.getByTestId(ids.userMenuProfile)).toBeFocused();

  await page.keyboard.press('ArrowDown');
  await expect(page.getByTestId(ids.userMenuReplayTour)).toBeFocused();

  await page.keyboard.press('ArrowDown');
  await expect(page.getByTestId(ids.userMenuInstance)).toBeFocused();
});

test('ReplayTour_WhenChosen_ShouldReturnFocusToUserButton', async ({ mount, page }) => {
  await stubs(page);
  await mount(<TourHarness />, { hooksConfig: { fullWindow: true, route: stories } });
  await page.getByTestId(ids.userButton).click();

  await page.getByTestId(ids.userMenuReplayTour).click();

  await expect(page.getByTestId(ids.userMenu)).toHaveCount(0);
  await expect(page.getByTestId(ids.userButton)).toBeFocused();
});
