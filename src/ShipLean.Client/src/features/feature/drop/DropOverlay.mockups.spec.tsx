import { expect, test } from '@playwright/experimental-ct-react';
import { featureTestIds as ids } from '../testIds';
import { DropOverlayHarness } from './ct/DropOverlayHarness';

test('DropOverlay_WhenMockupsOffered_ShouldShowTheTickWithItsHint', async ({ mount, page }) => {
  await mount(<DropOverlayHarness names={['dashboard.png']} offered={true} checked />);

  await expect(page.getByTestId(ids.dropMockupTick)).toBeChecked();
  await expect(page.getByText('These are screen mock-ups')).toBeVisible();
  await expect(page.getByTestId(ids.dropMockupHint)).toHaveText(
    'They show on this Feature and under Design › Mock-ups.',
  );
  await expect(page.getByTestId(ids.dropPairNote)).toHaveCount(0);
});

test('DropOverlay_WhenNotOffered_ShouldShowNoTick', async ({ mount, page }) => {
  await mount(<DropOverlayHarness names={['a-light.png', 'a-dark.png']} offered={false} />);

  await expect(page.getByTestId(ids.dropOverlay)).toBeVisible();
  await expect(page.getByTestId(ids.dropMockupTick)).toHaveCount(0);
  await expect(page.getByTestId(ids.dropPairNote)).toHaveCount(0);
});

test('DropOverlay_WhenTickChanged_ShouldCallOnChange', async ({ mount, page }) => {
  await mount(<DropOverlayHarness names={['dashboard.png']} offered={true} />);

  await page.getByTestId(ids.dropMockupTick).click();

  await expect(page.getByTestId(ids.dropMockupTick)).toBeChecked();
});

test('DropOverlay_WhenTwoPicturesPair_ShouldShowThePairNote', async ({ mount, page }) => {
  await mount(
    <DropOverlayHarness names={['home.light.png', 'home.dark.png']} offered={true} checked />,
  );

  await expect(page.getByTestId(ids.dropPairNote)).toHaveText(
    "A light and a dark picture with the same name become one screen that follows the viewer's theme.",
  );
});

test.describe('on a phone', () => {
  test.use({ viewport: { width: 390, height: 844 } });

  test('DropOverlay_WhenPhone_ShouldKeepTheTickAboveTheList', async ({ mount, page }) => {
    await mount(
      <DropOverlayHarness names={['home.light.png', 'home.dark.png']} offered={true} checked />,
    );

    const tick = await page.getByTestId(ids.dropMockupTick).boundingBox();
    const firstRow = await page.getByTestId(ids.dropOutcome).first().boundingBox();
    const dialog = await page.getByTestId(ids.dropOverlay).boundingBox();
    expect(tick!.y + tick!.height).toBeLessThanOrEqual(firstRow!.y);
    expect(tick!.x + tick!.width).toBeLessThanOrEqual(390);
    expect(dialog!.x + dialog!.width).toBeLessThanOrEqual(390);
  });
});
