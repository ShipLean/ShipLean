import { expect, test } from '@playwright/experimental-ct-react';
import { touchTestIds } from '../../../../touch/testIds';
import { demosTestIds as ids } from '../../../demos/testIds';
import { AssetDialogHarness } from './dialog/AssetDialogHarness';
import { stubAssetApi } from './dialog/assetStub';
import { adminProject, assets } from './ct/assetsData';

const project = adminProject.id;
const CLIP = assets.assets[7];

async function expectNoSidewaysScroll(page: import('playwright').Page) {
  const widths = await page.evaluate(() => {
    const dialog = document.querySelector('[data-testid="demo-asset-dialog"]')!;
    const body = [...dialog.querySelectorAll('div')].find(
      (div) => div.scrollHeight > 0 && getComputedStyle(div).overflow === 'auto',
    )!;
    return {
      page: document.documentElement.scrollWidth,
      window: window.innerWidth,
      dialog: dialog.scrollWidth,
      dialogClient: dialog.clientWidth,
      body: body.scrollWidth,
      bodyClient: body.clientWidth,
    };
  });
  expect(widths.page).toBeLessThanOrEqual(widths.window);
  expect(widths.dialog).toBeLessThanOrEqual(widths.dialogClient);
  expect(widths.body).toBeLessThanOrEqual(widths.bodyClient);
}

test('Dialog_OnAPhone_ShouldFillTheScreenWithSaveAtTheTop', async ({ mount, page }) => {
  expect(page.viewportSize()?.width, 'phone specs run only in the CT phone project').toBe(390);
  await stubAssetApi(page);
  await mount(<AssetDialogHarness projectId={project} assetId={null} />);
  await page.getByTestId(ids.demoAssetFile).setInputFiles({
    name: 'cinematic-build.mp3',
    mimeType: 'audio/mpeg',
    buffer: Buffer.alloc(1000, 1),
  });

  const box = (await page.getByTestId(ids.demoAssetDialog).boundingBox())!;
  const viewport = page.viewportSize()!;
  expect(box.x).toBe(0);
  expect(box.width).toBe(viewport.width);
  expect(box.height).toBe(viewport.height);
  const primary = page.getByTestId(touchTestIds.dialogPrimary);
  await expect(primary.getByTestId(ids.demoAssetSave)).toHaveText('Add asset');
  await expect(page.getByTestId(ids.demoAssetSave)).toHaveCount(1);
  const save = (await page.getByTestId(ids.demoAssetSave).boundingBox())!;
  expect(save.y).toBeLessThan(80);
  await expect(page.getByTestId(ids.demoAssetCancel)).toBeVisible();
});

test('Dialog_OnAPhone_ShouldKeepEveryControlTapSizedAndNotScrollSideways', async ({
  mount,
  page,
}) => {
  await stubAssetApi(page);
  await mount(<AssetDialogHarness projectId={project} assetId={CLIP.id} />);
  await expect(page.getByTestId(ids.demoAssetDialog)).toContainText(CLIP.fileName);

  await expectNoSidewaysScroll(page);
  const controls = [
    page.getByTestId(ids.demoAssetName),
    page.getByTestId(ids.demoAssetKind),
    page.getByTestId(ids.demoAssetWhen),
    page.getByTestId(ids.demoAssetSource),
    page.getByTestId(ids.demoAssetSave),
    page.getByTestId(ids.demoAssetCancel),
    page.getByTestId(ids.demoAssetRemove),
    page.getByTestId(ids.demoAssetFile).locator('xpath=..'),
  ];
  for (const control of controls) {
    expect((await control.boundingBox())!.height).toBeGreaterThanOrEqual(32);
  }
});

test('Dialog_OnAPhoneWithTextThatHasNoSpaces_ShouldWrapIt', async ({ mount, page }) => {
  const long = {
    ...CLIP,
    fileName: `${'f'.repeat(120)}.mp4`,
    name: 'N'.repeat(120),
    whenToUse: 'W'.repeat(500),
    source: 'S'.repeat(300),
  };
  await stubAssetApi(page, { list: { ...assets, assets: [long] } });
  await mount(<AssetDialogHarness projectId={project} assetId={long.id} />);
  await expect(page.getByTestId(ids.demoAssetDialog)).toContainText('ffff');

  await expectNoSidewaysScroll(page);
});

test('Dialog_OnAPhoneWhenTheNameIsInUse_ShouldShowTheRefusalWithinTheScreen', async ({
  mount,
  page,
}) => {
  await stubAssetApi(page, {
    refuse: () => ({
      status: 409,
      json: {
        error:
          'This project already has an asset with that name. Choose another name, or replace its file instead.',
        code: 'conflict',
        field: 'name',
      },
    }),
  });
  await mount(<AssetDialogHarness projectId={project} assetId={CLIP.id} />);

  await page.getByTestId(ids.demoAssetSave).click();

  await expect(page.getByTestId(ids.demoAssetNameError)).toBeVisible();
  await expect(page.getByTestId(ids.demoAssetName)).toBeFocused();
  await expectNoSidewaysScroll(page);
});
