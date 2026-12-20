import { expect, test } from '@playwright/experimental-ct-react';
import { componentTestIds } from '../../../../components/testIds';
import { demosTestIds as ids } from '../../../demos/testIds';
import { AssetDialog } from './AssetDialog';
import { assets } from './ct/assetsData';

test('AssetDialog_WhenAdding_ShouldShowItsTitleAndClose', async ({ mount, page }) => {
  let closed = 0;
  await mount(
    <AssetDialog
      projectId="p-ship"
      assets={assets}
      asset={null}
      onClose={() => {
        closed += 1;
      }}
    />,
  );

  const dialog = page.getByTestId(ids.demoAssetDialog);
  await expect(dialog).toContainText('Add asset');
  await dialog.getByTestId(componentTestIds.dialogClose).click();
  expect(closed).toBe(1);
});

test('AssetDialog_WhenEditing_ShouldShowTheEditTitle', async ({ mount, page }) => {
  await mount(
    <AssetDialog
      projectId="p-ship"
      assets={assets}
      asset={assets.assets[0]}
      onClose={() => undefined}
    />,
  );

  await expect(page.getByTestId(ids.demoAssetDialog)).toContainText('Edit asset');
});
