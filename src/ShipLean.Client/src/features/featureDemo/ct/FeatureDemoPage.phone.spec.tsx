import { expect, test } from '@playwright/experimental-ct-react';
import { stubShell } from '../../../pages/screenshots/shellStub';
import { demosTestIds as demo } from '../../demos/testIds';
import { pagesTestIds } from '../../pages/testIds';
import { featureDemoTestIds as ids } from '../testIds';
import { FeatureDemoPageHarness } from './FeatureDemoPageHarness';
import { DEMO_READS, featureDemos } from './featureDemos';

const hooks = { hooksConfig: { route: '/p/SHIP/items/SHIP-99/demo', fullWindow: true } };

for (const scheme of ['light', 'dark'] as const) {
  test(`FeatureDemoPage_WhenOnAPhone_ShouldStackWithNoSidewaysScroll_${scheme}`, async ({
    mount,
    page,
  }) => {
    await stubShell(page);
    await page.route(DEMO_READS, (route) => route.fulfill({ json: featureDemos.nested }));
    await page.emulateMedia({ colorScheme: scheme });
    await mount(<FeatureDemoPageHarness />, hooks);
    await expect(page.getByTestId(demo.demoChapter)).toHaveCount(
      featureDemos.nested.chapters.length,
    );

    expect(await page.evaluate(() => document.documentElement.scrollWidth)).toBe(390);
    await expect(page.getByTestId(ids.featureDemoFacts)).toHaveText(
      'Finished 21 Oct · built in 16 days',
    );
    const top = async (id: string) => (await page.getByTestId(id).boundingBox())!.y;
    const order = [
      await top(demo.demoStatusBand),
      await top(demo.demoPlayer),
      await top(demo.demoChapters),
      await top(ids.featureDemoCovered),
      await top(demo.demoScript),
    ];
    expect(order).toEqual([...order].sort((a, b) => a - b));
    // Tall enough that nothing scrolls while the shot is taken, or the video's mask lands beside it.
    await page.setViewportSize({ width: 390, height: 1400 });
    await expect(page.getByTestId(pagesTestIds.featureDemoPage)).toHaveScreenshot(
      `feature-demo-page-phone-${scheme}.png`,
      { mask: [page.getByTestId(demo.demoVideo)], maskColor: '#0d1420' },
    );
  });
}

test('FeatureDemoPage_WhenOnAPhoneAndUnfinished_ShouldLeaveOutTheFactsLine', async ({
  mount,
  page,
}) => {
  await stubShell(page);
  await page.route(DEMO_READS, (route) => route.fulfill({ json: featureDemos.notFinished }));
  await mount(<FeatureDemoPageHarness />, hooks);
  await expect(page.getByTestId(ids.featureDemoTitle)).toBeVisible();

  await expect(page.getByTestId(ids.featureDemoFacts)).toHaveCount(0);
});
