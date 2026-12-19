import { expect, test } from '@playwright/experimental-ct-react';
import { priya } from '../../workItem/ct/fixtures';
import { stubApi } from '../../workItem/ct/stubApi';
import { stubComments } from '../../workItem/ct/stubDetails';
import { stubSide } from '../../workItem/ct/stubSide';
import { WorkItemFormHarness } from '../../workItem/ct/WorkItemFormHarness';
import { designReviewTestIds as dr } from '../../designReview/testIds';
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

test('Strip_WhenPhoneAndDesignHasACountAndReview_ShouldKeepTheNameReadable', async ({
  mount,
  page,
}) => {
  const body = mockups(3, 1);
  const name = 'setup-choices.html';
  body.pages.push({
    id: 'd1',
    name,
    sizeBytes: 96000,
    design: true,
    openComments: 3,
    screenMockup: false,
    version: {
      name,
      attachmentId: 'd1',
      version: 3,
      versions: 3,
      uploadedLabel: '09:30',
      uploadedBy: 'Claude Code',
    },
    toAnswer: 2,
  });
  await stubApi(page, feature);
  await stubSide(page, priya, [], []);
  await stubComments(page, priya, []);
  await stubFeature(page);
  await stubDesignOn(page, true, true);
  await stubMockups(page, body);
  const screen = await mount(<WorkItemFormHarness itemKey="SHIP-100" />, {
    hooksConfig: { route: '/p/SHIP/items/SHIP-100' },
  });
  const entry = screen.getByTestId(dr.featureDesignEntry);
  await expect(entry).toBeVisible();
  const box = await entry.getByText(name, { exact: true }).boundingBox();
  // Cut to one letter by the counts and Review sharing its row, the name was about 10px wide.
  expect(box!.width).toBeGreaterThanOrEqual(120);
});
