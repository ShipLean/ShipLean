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

for (const [name, tokens, button] of [
  ['Use_thousands', { own: 60, childSum: null }, ids.useThousands],
  ['Use_the_sum', { own: 120_000, childSum: 165_000 }, ids.useSum],
] as const) {
  test(`${name}_is_at_least_32_by_32_on_touch`, async ({ mount, page }) => {
    await mount(
      <EstimateFieldHarness tokens={{ ...tokens, left: 0, unestimated: 0, sumOver: false }} />,
      { hooksConfig: { fullWindow: true } },
    );

    const box = await page.getByTestId(button).boundingBox();

    expect(box!.height).toBeGreaterThanOrEqual(32);
    expect(box!.width).toBeGreaterThanOrEqual(32);
  });
}
