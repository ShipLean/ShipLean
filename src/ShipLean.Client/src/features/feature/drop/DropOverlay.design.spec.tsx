import { expect, test } from '@playwright/experimental-ct-react';
import { designReviewTestIds as ids } from '../../designReview/testIds';
import { DropOverlayHarness } from './ct/DropOverlayHarness';

test('DropOverlay_WhenAnHtmlFileIsChosen_ShouldOfferTheDesignTick', async ({ mount, page }) => {
  await mount(
    <DropOverlayHarness names={['setup-choices.html']} offered={true} designOffered={true} />,
  );

  await expect(page.getByTestId(ids.attachDesignTick)).not.toBeChecked();
  await expect(page.getByText('This is a design to review')).toBeVisible();
  await expect(
    page.getByText('People can comment on it and answer its choices. For HTML pages.'),
  ).toBeVisible();
  await page.getByTestId(ids.attachDesignTick).click();
  await expect(page.getByTestId(ids.attachDesignTick)).toBeChecked();
});

test('DropOverlay_WhenDesignReviewOff_ShouldShowNoDesignTick', async ({ mount, page }) => {
  await mount(
    <DropOverlayHarness names={['setup-choices.html']} offered={true} designOffered={false} />,
  );

  await expect(page.getByTestId(ids.attachDesignTick)).toHaveCount(0);
  await expect(page.getByText('This is a design to review')).toHaveCount(0);
});

test.describe('on a phone', () => {
  test.use({ viewport: { width: 390, height: 844 } });

  test('DropOverlay_WhenPhone_ShouldFitTheDesignTick', async ({ mount, page }) => {
    await mount(
      <DropOverlayHarness
        names={['setup-choices.html']}
        offered={true}
        designOffered={true}
        designChecked
      />,
    );

    const tick = await page.getByTestId(ids.attachDesignTick).boundingBox();
    expect(tick!.x + tick!.width).toBeLessThanOrEqual(390);
    await page.screenshot({ path: '/tmp/s2551-SHIP-2568/shots/attach.phone.png' });
  });
});
