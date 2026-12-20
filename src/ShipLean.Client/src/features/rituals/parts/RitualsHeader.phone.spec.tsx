import { expect, test } from '@playwright/experimental-ct-react';
import { LONG_RITUAL_NAME } from '../fixtures';
import { ritualsTestIds as ids } from '../testIds';
import { RitualsHeader } from './RitualsHeader';

// The bar of every Rituals screen on a phone (390 px) with the long ritual name of the shared fixtures: the title wraps, the
// buttons stay in view and nothing scrolls sideways, in light and dark. The 1280 px version is RitualsHeader.spec.tsx.
for (const scheme of ['light', 'dark'] as const) {
  test(`RitualsHeader_WhenTitleIsLong_ShouldWrapItAndKeepTheButtonsInView_${scheme}`, async ({
    mount,
    page,
  }) => {
    await page.setViewportSize({ width: 390, height: 844 });
    await page.emulateMedia({ colorScheme: scheme });
    await mount(
      <RitualsHeader
        title={LONG_RITUAL_NAME}
        subtitle="Prompts an agent runs on a schedule"
        beside={<span data-testid="beside">On</span>}
        actions={
          <>
            <button type="button" data-testid="run-now" className="btn">
              Run now
            </button>
            <button type="button" data-testid="edit" className="btn">
              Edit
            </button>
          </>
        }
      />,
    );

    await expect(page.getByTestId(ids.pageTitle)).toHaveText(LONG_RITUAL_NAME);
    // The long name needs more than one line at 390 px.
    const title = (await page.getByTestId(ids.pageTitle).boundingBox())!;
    expect(title.height).toBeGreaterThan(40);
    await expect(page.getByTestId(ids.pageSubtitle)).toBeVisible();
    await expect(page.getByTestId('beside')).toBeVisible();
    const edit = (await page.getByTestId('edit').boundingBox())!;
    expect(edit.x + edit.width).toBeLessThanOrEqual(390);
    const bar = (await page.locator('header').boundingBox())!;
    expect(bar.x).toBe(0);
    expect(bar.width).toBe(390);
    const sizes = await page.evaluate(() => ({
      scroll: document.documentElement.scrollWidth,
      client: document.documentElement.clientWidth,
    }));
    expect(sizes.scroll).toBeLessThanOrEqual(sizes.client);
  });
}

test('RitualsHeader_WhenOnlyATitle_ShouldShowNoSubtitleOrButtons', async ({ mount, page }) => {
  await mount(<RitualsHeader title="New ritual" />);

  await expect(page.getByTestId(ids.pageTitle)).toHaveText('New ritual');
  await expect(page.getByTestId(ids.pageSubtitle)).toHaveCount(0);
});
