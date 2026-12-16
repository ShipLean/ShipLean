import { expect, test } from '@playwright/experimental-ct-react';
import { AppRoutes } from '../../../AppRoutes';
import { checkoutV2, stubFeaturePage } from '../../../pages/screenshots/fixtures/feature';
import { touchTestIds } from '../../../touch/testIds';
import { attachmentTestIds as ids } from '../testIds';
import { stubVideoPage } from './ct/stubVideoPage';
import { videoOnCheckout, videoOnCheckoutRoute } from './ct/videoOnCheckout';

// The video page on the CT phone project, mounted as the real page so the shell's top bar is there.

test('VideoScreen_WhenOpenedOnAPhone_ShouldStackHeaderPlayerAndPanelWithTheBackLinkInTheTopBar', async ({
  mount,
  page,
}) => {
  await stubFeaturePage(page, checkoutV2);
  await stubVideoPage(page, videoOnCheckout);
  await mount(<AppRoutes />, { hooksConfig: { route: videoOnCheckoutRoute } });
  await expect(page.getByTestId(ids.videoPlayer)).toBeVisible();

  const header = await page.getByTestId(ids.videoHeader).boundingBox();
  const stage = await page.getByTestId(ids.videoStage).boundingBox();
  const panel = await page.getByTestId(ids.videoAbout).boundingBox();
  expect(header!.y + header!.height).toBeLessThanOrEqual(stage!.y + 1);
  expect(stage!.y + stage!.height).toBeLessThanOrEqual(panel!.y + 1);
  expect(stage!.width).toBe(header!.width);
  await expect(page.getByTestId(ids.videoBack)).toHaveCount(0);
  await expect(page.getByTestId(ids.videoKeys)).toBeHidden();
  await expect(page.getByTestId(touchTestIds.topBarBack)).toHaveAttribute('aria-label', 'SHIP-100');
  await expect(page.getByTestId(touchTestIds.topBarBack)).toHaveAttribute(
    'href',
    '/p/SHIP/items/SHIP-100',
  );
});
