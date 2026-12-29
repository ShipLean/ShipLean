import { expect, test } from '@playwright/experimental-ct-react';
import { estimateTestIds } from '../../../components/estimate/testIds';
import { FeatureBoardSlot } from '../../../slots/FeatureBoardSlot';
import { PROJECT } from '../../taskboard/ct/fixtures';
import { stubTokenProject } from '../../taskboard/ct/tokenFixtures';
import { featureBoardTestIds as ids } from '../testIds';
import { PARENT_KEY } from './fixtures';
import { stubFeatureBoard } from './stubFeatureBoard';
import { TOKEN_PARENT_VIEW } from './tokenFixtures';

const route = { hooksConfig: { route: `/p/SHIP/items/${PARENT_KEY}/board` } };

test('TokenFeatureBoard_Header_ShouldShowTheEstimateAndWhatIsLeft', async ({ mount, page }) => {
  await stubFeatureBoard(page, TOKEN_PARENT_VIEW);
  await stubTokenProject(page);
  await mount(<FeatureBoardSlot project={PROJECT} itemKey={PARENT_KEY} />, route);

  await expect(page.getByTestId(ids.points)).toHaveText('590k +1? tokens, 270k left');
  await expect(page.getByTestId(ids.header)).not.toContainText('pts');
});

test('TokenFeatureBoard_Header_ShouldSayWhatIsUnestimatedOnWhatIsLeft', async ({ mount, page }) => {
  await stubFeatureBoard(page, TOKEN_PARENT_VIEW);
  await stubTokenProject(page);
  await mount(<FeatureBoardSlot project={PROJECT} itemKey={PARENT_KEY} />, route);

  const left = page.getByTestId(ids.points).getByTestId(estimateTestIds.total).last();
  await expect(left).toHaveText('270k');
  await expect(left).toHaveAttribute('title', '270,000 tokens, plus 1 unestimated');
});

test('TokenFeatureBoard_Header_WhenNothingIsEstimated_ShouldNotSayZero', async ({
  mount,
  page,
}) => {
  const header = {
    ...TOKEN_PARENT_VIEW.header,
    tokens: { total: 0, left: 0, unestimated: 3 },
  };
  await stubFeatureBoard(page, { ...TOKEN_PARENT_VIEW, header });
  await stubTokenProject(page);
  await mount(<FeatureBoardSlot project={PROJECT} itemKey={PARENT_KEY} />, route);

  await expect(page.getByTestId(ids.points)).toHaveText('? tokens');
});

test('TokenFeatureBoard_Header_ShouldFillTheBarByClosedTasks', async ({ mount, page }) => {
  await stubFeatureBoard(page, TOKEN_PARENT_VIEW);
  await stubTokenProject(page);
  await mount(<FeatureBoardSlot project={PROJECT} itemKey={PARENT_KEY} />, route);

  const bar = page.getByTestId(ids.tasks).getByTestId(ids.pointsBar);
  await expect(bar).toHaveAttribute('data-percent', '40');
});

test('TokenFeatureBoard_Sections_ShouldShowTheirTotals', async ({ mount, page }) => {
  await stubFeatureBoard(page, TOKEN_PARENT_VIEW);
  await stubTokenProject(page);
  await mount(<FeatureBoardSlot project={PROJECT} itemKey={PARENT_KEY} />, route);

  const totals = page.getByTestId(ids.sectionPoints);
  await expect(totals).toHaveText(['185k tokens', '405k +1? tokens', '0 tokens']);
  await expect(totals.first().getByTestId(estimateTestIds.total)).toHaveAttribute(
    'title',
    '185,000 tokens',
  );
});
