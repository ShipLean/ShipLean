import { expect, test } from '@playwright/experimental-ct-react';
import { feature } from '../../feature/ct/stubFeature';
import { FeatureDemoSection } from '../FeatureDemoSection';
import { featureDemoTestIds as ids } from '../testIds';
import { DEMO_READS, featureDemos } from './featureDemos';

for (const [name, dto, action] of [
  ['ready', featureDemos.ready, ids.featureDemoSectionOpen],
  ['none', featureDemos.none, ids.featureDemoSectionCreate],
] as const) {
  test(`FeatureDemoSection_WhenOnAPhone_ShouldFitWithNoSidewaysScroll_${name}`, async ({
    mount,
    page,
  }) => {
    await page.route(DEMO_READS, (route) => route.fulfill({ json: dto }));
    const component = await mount(<FeatureDemoSection item={feature} projectKey="SHIP" />);
    const button = page.getByTestId(action);
    await expect(button).toBeVisible();

    expect(await page.evaluate(() => document.documentElement.scrollWidth)).toBe(390);
    expect((await button.boundingBox())!.height).toBeGreaterThanOrEqual(32);
    await expect(component).toHaveScreenshot(`feature-demo-section-phone-${name}.png`);
  });
}
