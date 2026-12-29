import { expect, test } from '@playwright/experimental-ct-react';
import { TOKEN_SAMPLES } from '../../../components/estimate/ct/tokenSamples';
import { estimateTestIds } from '../../../components/estimate/testIds';
import { priya } from '../../workItem/ct/fixtures';
import { stubApi } from '../../workItem/ct/stubApi';
import { stubComments } from '../../workItem/ct/stubDetails';
import { stubSide } from '../../workItem/ct/stubSide';
import { WorkItemFormHarness } from '../../workItem/ct/WorkItemFormHarness';
import { feature, stubFeature } from '../ct/stubFeature';
import { featureTestIds as ids } from '../testIds';

const route = { hooksConfig: { route: '/p/SHIP/items/SHIP-100' } };

test('FeatureChildren_WhenTouch_ShouldPutTheEstimateAboveTheOwner', async ({ mount, page }) => {
  const [first] = feature.children;
  const item = {
    ...feature,
    tokens: TOKEN_SAMPLES.sumOnly,
    children: [
      {
        ...first!,
        title: 'Filter a board by tag, from the menu, the address and a click on a card',
        assignee: priya,
        sprint: { id: 'sp24', name: 'Sprint 24', status: 'current' as const },
        tokens: { ...TOKEN_SAMPLES.sumOnly, childSum: 1_250_000, unestimated: 12 },
      },
    ],
  };
  await stubApi(page, item);
  await stubSide(page, priya, [], []);
  await stubComments(page, priya, []);
  await stubFeature(page);
  const screen = await mount(<WorkItemFormHarness itemKey="SHIP-100" />, route);

  const row = screen.getByTestId(ids.childRow);
  const mark = (await row.getByTestId(estimateTestIds.mark).boundingBox())!;
  const owner = (await row.locator(':scope > :last-child').boundingBox())!;
  const title = (await row.getByTestId(ids.childTitle).boundingBox())!;
  const key = (await row.getByTestId(ids.childKey).boundingBox())!;
  const rowBox = (await row.boundingBox())!;
  expect(mark.y + mark.height).toBeLessThanOrEqual(owner.y);
  expect(Math.abs(mark.x + mark.width - (owner.x + owner.width))).toBeLessThanOrEqual(1);
  expect(title.x + title.width).toBeLessThanOrEqual(mark.x);
  expect(key.y).toBeGreaterThanOrEqual(title.y + title.height - 1);
  expect(mark.x + mark.width).toBeLessThanOrEqual(rowBox.x + rowBox.width);
  expect(await row.evaluate((el) => el.scrollWidth <= el.clientWidth)).toBe(true);
});
