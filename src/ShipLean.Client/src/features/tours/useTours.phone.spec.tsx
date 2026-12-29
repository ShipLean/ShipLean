import { expect, test } from '@playwright/experimental-ct-react';
import type { Page } from 'playwright';
import { stubInstance } from '../auth/authFixtures';
import { meDto, stubShell } from '../shell/shellFixtures';
import { tourHarnessIds as ids } from './ct/harnessIds';
import { TourHarness } from './ct/TourHarness';
import { toursTestIds } from './testIds';
import { stubTours } from './tourFixtures';

const me = meDto({ timeZone: 'Asia/Bangkok', tours: { enabled: true, seen: {} } });

// The popover's edges within the 390×844 viewport, and each button smaller than --touch-target (32px).
async function problems(page: Page) {
  const found: string[] = [];
  const box = (await page.getByTestId(toursTestIds.tourPopover).boundingBox())!;
  if (box.x < 0 || box.y < 0 || box.x + box.width > 390 || box.y + box.height > 844)
    found.push(`popover outside the viewport: ${JSON.stringify(box)}`);
  const buttons = [toursTestIds.tourClose, toursTestIds.tourPrev];
  const next = (await page.getByTestId(toursTestIds.tourNext).count())
    ? toursTestIds.tourNext
    : toursTestIds.tourDone;
  for (const id of [...buttons, next]) {
    const size = (await page.getByTestId(id).boundingBox())!;
    if (size.width < 32 || size.height < 32) found.push(`${id} is ${size.width}×${size.height}`);
  }
  return found;
}

test('useTours_WhenOnAPhone_ShouldFitTheViewportWithTouchTargets', async ({ mount, page }) => {
  await page.emulateMedia({ reducedMotion: 'reduce' });
  await stubShell(page, { me });
  await stubInstance(page);
  await stubTours(page, { me });
  await mount(<TourHarness />, {
    hooksConfig: { fullWindow: true, route: '/p/SHIP/backlogs/stories' },
  });

  await page.getByTestId(ids.ready).click();

  const popover = page.getByTestId(toursTestIds.tourPopover);
  await expect(popover).toHaveAttribute('data-step', '0');
  expect(await problems(page)).toEqual([]);
  await page.getByTestId(toursTestIds.tourNext).click();
  await expect(popover).toHaveAttribute('data-step', '1');
  expect(await problems(page)).toEqual([]);
});
