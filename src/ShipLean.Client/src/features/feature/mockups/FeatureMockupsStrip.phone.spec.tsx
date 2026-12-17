import { expect, test } from '@playwright/experimental-ct-react';
import { priya } from '../../workItem/ct/fixtures';
import { stubApi } from '../../workItem/ct/stubApi';
import { stubComments } from '../../workItem/ct/stubDetails';
import { stubSide } from '../../workItem/ct/stubSide';
import { WorkItemFormHarness } from '../../workItem/ct/WorkItemFormHarness';
import { stubDesignOn } from '../ct/stubDesign';
import { feature, stubFeature } from '../ct/stubFeature';
import { featureTestIds as ids } from '../testIds';
import { mockups, stubMockups } from './ct/stubMockups';

// The strip on the CT phone project (390×844).

test('Strip_WhenPhone_ShouldScrollTheFilm', async ({ mount, page }) => {
  await stubApi(page, feature);
  await stubSide(page, priya, [], []);
  await stubComments(page, priya, []);
  await stubFeature(page);
  await stubDesignOn(page, true);
  await stubMockups(page, mockups(9, 1));
  const screen = await mount(<WorkItemFormHarness itemKey="SHIP-100" />, {
    hooksConfig: { route: '/p/SHIP/items/SHIP-100' },
  });
  const film = screen.getByTestId(ids.mockupStripFilm);
  await expect(film).toBeVisible();
  const sizes = await film.evaluate((node) => ({
    scroll: node.scrollWidth,
    client: node.clientWidth,
    overflowX: getComputedStyle(node).overflowX,
  }));
  expect(sizes.scroll).toBeGreaterThan(sizes.client);
  expect(sizes.overflowX).toBe('auto');
  // The page itself does not scroll sideways.
  expect(await page.evaluate(() => document.documentElement.scrollWidth)).toBeLessThanOrEqual(390);
  await expect(screen.getByTestId(ids.mockupStripOpen)).toBeVisible();
});
