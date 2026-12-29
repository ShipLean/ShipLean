import { expect, test } from '@playwright/experimental-ct-react';
import { EstimateFieldHarness } from './ct/EstimateFieldHarness';
import { estimateTestIds as ids } from './testIds';

test('At_390_wide_the_field_fills_the_width_without_overflow', async ({ mount, page }) => {
  await mount(
    <EstimateFieldHarness
      tokens={{ own: 120_000, childSum: 165_000, left: 120_000, unestimated: 3, sumOver: true }}
    />,
    { hooksConfig: { fullWindow: true } },
  );

  const field = await page.getByTestId(ids.field).boundingBox();
  const input = await page.getByTestId(ids.fieldInput).boundingBox();

  expect(input!.width).toBeGreaterThan(350);
  expect(input!.width).toBeCloseTo(field!.width, 0);
  expect(await page.evaluate(() => document.documentElement.scrollWidth)).toBeLessThanOrEqual(390);
});
