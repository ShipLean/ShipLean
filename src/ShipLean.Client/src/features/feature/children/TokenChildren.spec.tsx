import { expect, test } from '@playwright/experimental-ct-react';
import type { TokenEstimateDto } from '@shiplean/core/api/estimates';
import type { WorkItemDto } from '@shiplean/core/api/workItems';
import { TOKEN_SAMPLES } from '../../../components/estimate/ct/tokenSamples';
import { estimateTestIds } from '../../../components/estimate/testIds';
import { priya } from '../../workItem/ct/fixtures';
import { stubApi } from '../../workItem/ct/stubApi';
import { stubComments } from '../../workItem/ct/stubDetails';
import { stubSide } from '../../workItem/ct/stubSide';
import { WorkItemFormHarness } from '../../workItem/ct/WorkItemFormHarness';
import { feature, stubFeature } from '../ct/stubFeature';
import { featureTestIds as ids } from '../testIds';

const at = { hooksConfig: { route: '/p/SHIP/items/SHIP-100' } };

type StubbedPage = Parameters<typeof stubApi>[0] &
  Parameters<typeof stubSide>[0] &
  Parameters<typeof stubComments>[0] &
  Parameters<typeof stubFeature>[0];

async function stubAll(page: StubbedPage, item: WorkItemDto) {
  await stubApi(page, item);
  await stubSide(page, priya, [], []);
  await stubComments(page, priya, []);
  await stubFeature(page);
}

const [first] = feature.children;
const story = (number: number, tokens?: TokenEstimateDto) => ({
  ...first!,
  id: `c${number}`,
  key: `SHIP-${number}`,
  tokens,
});

test('FeatureChildren_WhenTokenProject_ShouldMarkEachRowBeforeItsState', async ({
  mount,
  page,
}) => {
  await stubAll(page, {
    ...feature,
    tokens: TOKEN_SAMPLES.sumOnly,
    children: [
      story(141, TOKEN_SAMPLES.own),
      story(142, TOKEN_SAMPLES.sumOnly),
      story(143, TOKEN_SAMPLES.none),
      story(144, { ...TOKEN_SAMPLES.ownAndSum, sumOver: true }),
    ],
  });
  const screen = await mount(<WorkItemFormHarness itemKey="SHIP-100" />, at);

  const rows = screen.getByTestId(ids.childRow);
  const mark = (row: number) => rows.nth(row).getByTestId(estimateTestIds.mark);
  await expect(mark(0)).toHaveText('600k');
  await expect(mark(1)).toHaveText('Σ590k+1?');
  await expect(mark(2)).toHaveText('?');
  await expect(mark(3).getByTestId(estimateTestIds.sum)).toHaveClass(/text-caution/);
  const markBox = (await mark(0).boundingBox())!;
  const state = (await rows.nth(0).getByTestId(ids.childState).boundingBox())!;
  expect(markBox.x + markBox.width).toBeLessThanOrEqual(state.x);
});

test('FeatureChildren_WhenPointsProject_ShouldHaveNoMark', async ({ mount, page }) => {
  await stubAll(page, feature);
  const screen = await mount(<WorkItemFormHarness itemKey="SHIP-100" />, at);

  await expect(screen.getByTestId(ids.childRow).first()).toBeVisible();
  await expect(screen.getByTestId(estimateTestIds.mark)).toHaveCount(0);
});
