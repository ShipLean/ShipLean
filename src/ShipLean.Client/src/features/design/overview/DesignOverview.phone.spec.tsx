import { expect, test } from '@playwright/experimental-ct-react';
import { designSystemOk } from '../ct/designSystemFixture';
import { designTestIds as ids } from '../testIds';
import { OverviewHarness } from './overviewHarness';

test('Overview_OnAPhone_ShouldNotScrollSideways', async ({ mount, page }) => {
  await mount(<OverviewHarness design={designSystemOk} />);
  await expect(page.getByTestId(ids.checkRow).first()).toBeVisible();

  const widths = await page.evaluate(() => ({
    scroll: document.documentElement.scrollWidth,
    client: document.documentElement.clientWidth,
  }));
  expect(widths.scroll).toBeLessThanOrEqual(widths.client);
  expect(widths.client).toBe(390);
});

test('Overview_OnAPhone_ShouldGiveButtonsTheTouchHeight', async ({ mount, page }) => {
  await mount(<OverviewHarness design={designSystemOk} />);

  const buttons = [
    ...(await page.getByTestId(ids.tierButton).all()),
    page.getByTestId(ids.copyFix),
    page.getByTestId(ids.addToBacklog),
    page.getByTestId(ids.copyTryPrompt),
  ];
  for (const button of buttons) {
    const box = await button.boundingBox();
    expect(box?.height ?? 0).toBeGreaterThanOrEqual(32);
  }
});

test('Overview_OnAPhone_ShouldListChecksAndPutTheRailAfterThem', async ({ mount, page }) => {
  await mount(<OverviewHarness design={designSystemOk} />);

  const last = await page.getByTestId(ids.checkRow).last().boundingBox();
  const rail = await page.getByRole('complementary', { name: 'For agents' }).boundingBox();
  if (!last || !rail) throw new Error('the checks and the rail should render');
  expect(rail.y).toBeGreaterThanOrEqual(last.y + last.height);
});

test('Overview_OnAPhone_ShouldDrawTheLockupAtItsDesktopWidth', async ({ mount, page }) => {
  const dataUri = `data:image/svg+xml;base64,${btoa('<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 120 24"><rect width="120" height="24"/></svg>')}`;
  const system = designSystemOk.system!;
  const logos = ['lockup-light', 'lockup-dark'].map((key) => ({
    key,
    path: `${key}.svg`,
    dataUri,
  }));
  await mount(<OverviewHarness design={{ ...designSystemOk, system: { ...system, logos } }} />);

  await expect(page.getByTestId(ids.logo).locator('img')).toHaveCSS('width', '190px');
});
