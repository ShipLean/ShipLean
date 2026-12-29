import { expect, test } from '@playwright/experimental-ct-react';
import { touchTestIds as touch } from '../../../touch/testIds';
import { stubInstance } from '../../auth/authFixtures';
import { tourHarnessIds as harness } from '../../tours/ct/harnessIds';
import { TourHarness } from '../../tours/ct/TourHarness';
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
