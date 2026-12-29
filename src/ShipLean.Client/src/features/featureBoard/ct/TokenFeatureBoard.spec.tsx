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

test('TokenFeatureBoard_Header_ShouldFillTheBarByClosedTasks', async ({ mount, page }) => {
  await stubFeatureBoard(page, TOKEN_PARENT_VIEW);
  await stubTokenProject(page);
  await mount(<FeatureBoardSlot project={PROJECT} itemKey={PARENT_KEY} />, route);

  await expect(page.getByTestId(ids.pointsBar)).toHaveAttribute('data-percent', '40');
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
