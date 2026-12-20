import { expect, test } from '@playwright/experimental-ct-react';
import { demosTestIds as ids } from '../../../demos/testIds';
import { AssetsPanel } from './AssetsPanel';
import { adminProject, assets } from './ct/assetsData';
import { stubAssetFiles } from './ct/assetFiles';

test('Panel_OnAPhone_ShouldNotScrollSidewaysAndKeepEveryControlTapSized', async ({
  mount,
  page,
}) => {
  expect(page.viewportSize()?.width, 'phone specs run only in the CT phone project').toBe(390);
  await stubAssetFiles(page);
  await mount(<AssetsPanel project={adminProject} assets={assets} readOnly={false} />);
  const rows = page.getByTestId(ids.demoAssetRow);
  await expect(rows).toHaveCount(assets.assets.length);

  const widths = await page.evaluate(() => ({
    page: document.documentElement.scrollWidth,
    window: window.innerWidth,
  }));
  expect(widths.page).toBeLessThanOrEqual(widths.window);
  const longRow = rows.last();
  const panelBox = (await page.getByTestId(ids.demoAssetsPanel).boundingBox())!;
  const rowBox = (await longRow.boundingBox())!;
  expect(rowBox.x + rowBox.width).toBeLessThanOrEqual(panelBox.x + panelBox.width + 0.5);

  const controls = [
    page.getByTestId(ids.demoAssetsAdd),
    ...(await page.getByTestId(ids.demoAssetDownload).all()),
    ...(await page.getByTestId(ids.demoAssetEdit).all()),
    ...(await page.getByTestId(ids.demoAssetPlay).all()),
  ];
  expect(controls).toHaveLength(1 + 8 + 8 + 3);
  for (const control of controls) {
    expect((await control.boundingBox())!.height).toBeGreaterThanOrEqual(32);
  }
});

test('Row_OnAPhone_ShouldPutTheNoteUnderTheNameAndTheButtonsOnTheirOwnRow', async ({
  mount,
  page,
}) => {
  await stubAssetFiles(page);
  await mount(<AssetsPanel project={adminProject} assets={assets} readOnly={false} />);

  const row = page.getByTestId(ids.demoAssetRow).nth(0);
  const preview = (await row.getByTestId(ids.demoAssetPlay).boundingBox())!;
  const download = (await row.getByTestId(ids.demoAssetDownload).boundingBox())!;
  const edit = (await row.getByTestId(ids.demoAssetEdit).boundingBox())!;
  expect(download.y).toBeGreaterThan(preview.y + preview.height);
  expect(edit.y).toBe(download.y);
  const rowBox = (await row.boundingBox())!;
  expect(download.width + edit.width).toBeGreaterThan(rowBox.width * 0.8);
});
