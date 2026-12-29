import { expect, test } from '@playwright/experimental-ct-react';
import type { Page } from 'playwright';
import { touchTestIds as touch } from '../../../touch/testIds';
import { stubInstance } from '../../auth/authFixtures';
import { tourHarnessIds as harness } from '../../tours/ct/harnessIds';
import { TourHarness } from '../../tours/ct/TourHarness';
import { toursTestIds as tour } from '../../tours/testIds';
import { stubTours } from '../../tours/tourFixtures';
import { meDto, stubShell } from '../shellFixtures';
import { shellTestIds as ids } from '../testIds';

test('ReplayTour_WhenChosenInTheDrawer_ShouldCloseTheDrawer', async ({ mount, page }) => {
  // With a zone set, the shell has none to store.
  const me = meDto({ timeZone: 'Asia/Bangkok', timeZoneLabel: 'Asia/Bangkok (UTC+07:00)' });
  await stubShell(page, { me });
  // The user menu reads it; stubShell leaves it out.
  await stubInstance(page);
  await stubTours(page, { me });
  await mount(<TourHarness />, { hooksConfig: { route: '/p/SHIP/backlogs/stories' } });
  await page.getByTestId(touch.topBarMenu).tap();
  await page.getByTestId(touch.drawer).getByTestId(ids.userButton).tap();

  await page.getByTestId(ids.userMenuReplayTour).tap();

  await expect(page.getByTestId(harness.replays)).toHaveText('1');
  await expect(page.getByTestId(touch.drawer)).toHaveCount(0);
  // Where focus goes when the drawer closes any other way.
  await expect(page.getByTestId(touch.topBarMenu)).toBeFocused();
});

// Whether the element is what's on top at its own centre, leaving out the tour's SVG overlay (it has a hole there).
// driver.js turns pointer events off outside its target, which would hide a cover from hit testing, so they go back on for the look.
async function isUncovered(page: Page, testId: string) {
  const style = await page.addStyleTag({ content: '* { pointer-events: auto !important; }' });
  const uncovered = await page.getByTestId(testId).evaluate((element) => {
    const { x, y, width, height } = element.getBoundingClientRect();
    const top = document
      .elementsFromPoint(x + width / 2, y + height / 2)
      .find((found) => !(found instanceof SVGElement));
    return element.contains(top ?? null);
  });
  await style.evaluate((node) => (node as Element).remove());
  return uncovered;
}

test('ReplayTour_WhenRunFromTheDrawer_ShouldShowOverAnUncoveredTarget', async ({ mount, page }) => {
  await page.emulateMedia({ reducedMotion: 'reduce' });
  const me = meDto({
    timeZone: 'Asia/Bangkok',
    timeZoneLabel: 'Asia/Bangkok (UTC+07:00)',
    tours: { enabled: true, seen: { 'harness-one': 1, 'harness-two': 1, 'harness-missing': 1 } },
  });
  await stubShell(page, { me });
  await stubInstance(page);
  await stubTours(page, { me });
  await mount(<TourHarness />, { hooksConfig: { route: '/p/SHIP/backlogs/stories' } });
  await page.getByTestId(harness.ready).tap();
  await expect(page.getByTestId(harness.decision)).toHaveText('none');
  await page.getByTestId(touch.topBarMenu).tap();
  await page.getByTestId(touch.drawer).getByTestId(ids.userButton).tap();

  await page.getByTestId(ids.userMenuReplayTour).tap();

  const popover = page.getByTestId(tour.tourPopover);
  await expect(popover).toBeVisible();
  await expect(popover).toHaveAttribute('data-tour', 'harness-one');
  expect(await isUncovered(page, harness.targetA)).toBe(true);
  await expect(page.getByTestId(touch.drawer)).toHaveCount(0);
  await page.getByTestId(tour.tourNext).tap();
  await page.getByTestId(tour.tourDone).tap();
  await expect(popover).toHaveAttribute('data-tour', 'harness-two');
  await page.getByTestId(tour.tourDone).tap();
  await expect(popover).toHaveCount(0);
  // The drawer's opener, so not <body>.
  await expect(page.getByTestId(touch.topBarMenu)).toBeFocused();
});
