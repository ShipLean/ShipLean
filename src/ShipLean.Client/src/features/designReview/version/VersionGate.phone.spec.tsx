import { expect, test } from '@playwright/experimental-ct-react';
import { AppRoutes } from '../../../AppRoutes';
import { realtimeTestIds } from '../../realtime/testIds';
import { stubHub } from '../../retros/ct/retroFixtures';
import { designReviewTestIds as ids } from '../testIds';
import { REVIEW_DESIGN, reviewRoute, stubReview } from '../ct/stubReview';
import { gatePage } from './gatePage';

test('VersionGate_OnAPhoneWhenShowNowAndThePartIsGone_ShouldShowTheGoneNoteWithTheDraft', async ({
  mount,
  page,
}) => {
  await stubReview(page, 'ready', { framePage: gatePage('null') });
  const hub = await stubHub(page);
  await mount(<AppRoutes />, { hooksConfig: { route: reviewRoute() } });
  await expect(page.getByTestId(realtimeTestIds.liveDot)).toHaveAttribute('data-state', 'live');
  await page.getByTestId(ids.frame).contentFrame().locator('#send-picked').click();
  await page.getByTestId(ids.cardInput).fill('Half a thought');
  await hub.push({
    type: 'designReviewChanged',
    projectId: 'p1',
    clientId: null,
    workItemId: 'f1',
    designName: REVIEW_DESIGN,
    change: 'version',
    version: 4,
  });
  await expect(page.getByTestId(ids.versionBanner)).toContainText('v4 is ready');
  await page.getByTestId(ids.versionSwap).click();
  await expect(page.getByTestId(ids.versionBanner)).toContainText('v4 is here');
  await expect(page.getByTestId(ids.card)).toContainText("This part isn't in this version");
  await expect(page.getByTestId(ids.cardInput)).toHaveValue('Half a thought');
});
