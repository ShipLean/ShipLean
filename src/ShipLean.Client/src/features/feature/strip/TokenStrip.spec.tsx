import { expect, test } from '@playwright/experimental-ct-react';
import type { WorkItemDto } from '@shiplean/core/api/workItems';
import { TOKEN_SAMPLES } from '../../../components/estimate/ct/tokenSamples';
import { estimateTestIds } from '../../../components/estimate/testIds';
import { priya } from '../../workItem/ct/fixtures';
import { stubApi } from '../../workItem/ct/stubApi';
import { stubComments } from '../../workItem/ct/stubDetails';
import { stubSide } from '../../workItem/ct/stubSide';
import { WorkItemFormHarness } from '../../workItem/ct/WorkItemFormHarness';
import { workItemTestIds } from '../../workItem/testIds';
import { feature, stubFeature } from '../ct/stubFeature';
import { featureTestIds as ids } from '../testIds';

const at = { hooksConfig: { route: '/p/SHIP/items/SHIP-100' } };

type StubbedPage = Parameters<typeof stubApi>[0] &
  Parameters<typeof stubSide>[0] &
  Parameters<typeof stubComments>[0] &
  Parameters<typeof stubFeature>[0];

async function stubAll(page: StubbedPage, item: WorkItemDto) {
  const api = await stubApi(page, item);
  await stubSide(page, priya, [], []);
  await stubComments(page, priya, []);
  await stubFeature(page);
  return api;
}

test('FeatureStrip_WhenTokenProject_ShouldHaveTheEstimateAndSaveIt', async ({ mount, page }) => {
  const api = await stubAll(page, { ...feature, tokens: TOKEN_SAMPLES.sumOnly });
  const screen = await mount(<WorkItemFormHarness itemKey="SHIP-100" />, at);
  const strip = screen.getByTestId(ids.strip);

  await expect(strip.getByTestId(estimateTestIds.fieldInput)).toHaveAttribute(
    'placeholder',
    'Σ590k',
  );
  await expect(strip.getByTestId(estimateTestIds.fieldNote)).toHaveText(
    'Sum of 1 story, plus 1 unestimated',
  );

  await strip.getByTestId(estimateTestIds.fieldInput).fill('1.5m');
  await screen.getByTestId(workItemTestIds.save).click();

  await expect.poll(() => api.patches.length).toBe(1);
  expect(api.patches[0].changes.estimateTokens).toEqual({ value: 1_500_000 });
});

const left = `${ids.strip}-left`;

test('FeatureStrip_WhenTokenProject_ShouldShowWhatIsLeftAfterTheEstimate', async ({
  mount,
  page,
}) => {
  await stubAll(page, { ...feature, tokens: TOKEN_SAMPLES.sumOnly });
  const screen = await mount(<WorkItemFormHarness itemKey="SHIP-100" />, at);

  await expect(screen.getByTestId(left)).toHaveText('310k tokens');
  const estimate = (await screen.getByTestId(estimateTestIds.field).boundingBox())!;
  const cell = (await screen.getByTestId(left).boundingBox())!;
  expect(cell.x).toBeGreaterThanOrEqual(estimate.x + estimate.width);
});

test('FeatureStrip_WhenNothingIsEstimated_ShouldShowADashForLeft', async ({ mount, page }) => {
  await stubAll(page, { ...feature, tokens: TOKEN_SAMPLES.none });
  const screen = await mount(<WorkItemFormHarness itemKey="SHIP-100" />, at);

  await expect(screen.getByTestId(left)).toHaveText('—');
});

test('FeatureStrip_WhenPointsProject_ShouldHaveNoEstimate', async ({ mount, page }) => {
  await stubAll(page, feature);
  const screen = await mount(<WorkItemFormHarness itemKey="SHIP-100" />, at);

  await expect(screen.getByTestId(ids.stripChildrenCount)).toBeVisible();
  await expect(screen.getByTestId(estimateTestIds.field)).toHaveCount(0);
  await expect(screen.getByTestId(left)).toHaveCount(0);
});
