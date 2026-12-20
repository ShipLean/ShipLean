import { expect, test } from '@playwright/experimental-ct-react';
import { componentTestIds } from '../../../../components/testIds';
import { demosTestIds as ids } from '../../../demos/testIds';
import { FileBoxFor } from './dialog/FileBoxFor';
import { AssetDialogHarness } from './dialog/AssetDialogHarness';
import { harnessIds } from './dialog/harnessIds';
import { stubAssetApi, type StubOptions } from './dialog/assetStub';
import { adminProject } from './ct/assetsData';

const project = adminProject.id;
const MB = 1024 * 1024;
const song = {
  name: 'ship-it-lean.mp3',
  mimeType: 'audio/mpeg',
  buffer: Buffer.alloc(300_000, 1),
};

// Adds a file and presses Save, with the server holding its answer back.
async function startUpload(
  mount: Parameters<Parameters<typeof test>[2]>[0]['mount'],
  page: Parameters<Parameters<typeof test>[2]>[0]['page'],
  options: StubOptions = { hold: true, drop: true },
) {
  const api = await stubAssetApi(page, options);
  await mount(<AssetDialogHarness projectId={project} assetId={null} />);
  await page.getByTestId(ids.demoAssetFile).setInputFiles(song);
  await page.getByTestId(ids.demoAssetWhen).fill('Typed note');
  await page.getByTestId(ids.demoAssetSave).click();
  await expect.poll(() => api.writes.length).toBe(1);
  return api;
}

test('Upload_WhileTheServerHoldsTheRequest_ShouldShowProgressLockTheFieldsAndOfferCancel', async ({
  mount,
  page,
}) => {
  await startUpload(mount, page);

  const dialog = page.getByTestId(ids.demoAssetDialog);
  const bar = page.getByTestId(ids.demoAssetProgress);
  await expect(bar).toBeVisible();
  await expect(bar).toHaveAccessibleName('Upload progress');
  await expect(dialog).toContainText('ship-it-lean.mp3');
  await expect(dialog).toContainText(/\d+ of \d+ KB/);
  await expect(page.getByTestId(ids.demoAssetUploadCancel)).toBeVisible();
  await expect(page.getByTestId(ids.demoAssetName)).toBeDisabled();
  await expect(page.getByTestId(ids.demoAssetKind)).toBeDisabled();
  await expect(page.getByTestId(ids.demoAssetWhen)).toBeDisabled();
  await expect(page.getByTestId(ids.demoAssetSource)).toBeDisabled();
  await expect(page.getByTestId(ids.demoAssetSave)).toBeDisabled();
});

test('FileBox_WhenUploadingAFewMegabytes_ShouldShowTheNumbersLikeTheMockUp', async ({
  mount,
  page,
}) => {
  await mount(<FileBoxFor sent={5 * MB} total={8.1 * MB} saving={false} />);

  const box = page.getByTestId(ids.demoAssetUploadCancel).locator('xpath=..');
  await expect(box).toContainText('board-drag-side-by-side.mp4');
  await expect(box).toContainText('5.0 of 8.1 MB');
  await expect(page.getByTestId(ids.demoAssetProgress)).toHaveJSProperty('value', 5 * MB);
});

test('FileBox_WhenEveryByteIsSent_ShouldSaySavingInsteadOfTheNumbers', async ({ mount, page }) => {
  await mount(<FileBoxFor sent={8.1 * MB} total={8.1 * MB} saving />);

  const bar = page.getByTestId(ids.demoAssetProgress);
  await expect(bar).toBeVisible();
  await expect(bar.locator('xpath=..')).toContainText('Saving…');
  await expect(bar.locator('xpath=..')).not.toContainText('8.1 of');
});

test('Upload_WhenTheServerAnswers_ShouldCloseTheDialog', async ({ mount, page }) => {
  const api = await startUpload(mount, page, { hold: true });

  api.release();

  await expect(page.getByTestId(harnessIds.closes)).toHaveText('1');
  await expect(page.getByTestId(harnessIds.names)).toContainText('Ship it lean');
});

test('Upload_WhenCancelled_ShouldKeepEverythingTypedAndUnlockTheFields', async ({
  mount,
  page,
}) => {
  const api = await startUpload(mount, page);
  const readsBefore = api.reads();

  await page.getByTestId(ids.demoAssetUploadCancel).click();

  await expect(page.getByTestId(ids.demoAssetProgress)).toHaveCount(0);
  await expect(page.getByTestId(ids.demoAssetName)).toBeEnabled();
  await expect(page.getByTestId(ids.demoAssetName)).toHaveValue('Ship it lean');
  await expect(page.getByTestId(ids.demoAssetWhen)).toHaveValue('Typed note');
  await expect(page.getByTestId(ids.demoAssetDialog)).toContainText('ship-it-lean.mp3');
  await expect(page.getByTestId(ids.demoAssetSave)).toBeEnabled();
  await expect(page.getByTestId(ids.demoAssetError)).toHaveCount(0);
  await expect(page.getByTestId(harnessIds.closes)).toHaveText('0');
  // The file may have been saved before the cancel arrived: the settings are read again.
  await expect.poll(api.reads).toBeGreaterThan(readsBefore);
});

test('Upload_WhenEscapeIsPressed_ShouldCancelTheUploadAndClose', async ({ mount, page }) => {
  const api = await startUpload(mount, page);
  const readsBefore = api.reads();

  await page.keyboard.press('Escape');

  await expect(page.getByTestId(harnessIds.closes)).toHaveText('1');
  await expect(page.getByTestId(ids.demoAssetDialog)).toHaveCount(0);
  await expect.poll(api.reads).toBeGreaterThan(readsBefore);
});

test('Upload_WhenTheCloseButtonIsPressed_ShouldCancelTheUploadAndClose', async ({
  mount,
  page,
}) => {
  const api = await startUpload(mount, page);
  const readsBefore = api.reads();

  await page.getByTestId(componentTestIds.dialogClose).click();

  await expect(page.getByTestId(harnessIds.closes)).toHaveText('1');
  await expect.poll(api.reads).toBeGreaterThan(readsBefore);
});

test('Upload_WhenTheCancelButtonOfTheFooterIsPressed_ShouldCancelTheUploadAndClose', async ({
  mount,
  page,
}) => {
  const api = await startUpload(mount, page);
  const readsBefore = api.reads();

  await page.getByTestId(ids.demoAssetCancel).click();

  await expect(page.getByTestId(harnessIds.closes)).toHaveText('1');
  await expect.poll(api.reads).toBeGreaterThan(readsBefore);
});

test('Upload_WhenTheConnectionFails_ShouldSayItReadTheSettingsAgainAndKeepTheText', async ({
  mount,
  page,
}) => {
  const api = await startUpload(mount, page);
  const readsBefore = api.reads();

  api.release();

  await expect(page.getByTestId(ids.demoAssetError)).toHaveText(
    'The upload failed. Check your connection.',
  );
  await expect(page.getByTestId(ids.demoAssetWhen)).toHaveValue('Typed note');
  await expect(page.getByTestId(ids.demoAssetName)).toBeEnabled();
  await expect(page.getByTestId(ids.demoAssetSave)).toBeEnabled();
  await expect.poll(api.reads).toBeGreaterThan(readsBefore);
  await expect(page.getByTestId(harnessIds.closes)).toHaveText('0');
});

test('Upload_WhenCancelledButTheServerHadSavedIt_ShouldSaySoAndClose', async ({ mount, page }) => {
  await startUpload(mount, page, { hold: true });

  await page.getByTestId(ids.demoAssetUploadCancel).click();

  await expect(page.getByTestId(componentTestIds.toast)).toContainText('Saved Ship it lean');
  await expect(page.getByTestId(harnessIds.closes)).toHaveText('1');
  await expect(page.getByTestId(harnessIds.names)).toContainText('Ship it lean');
});

test('Upload_WhenTheAnswerIsLostButTheServerHadSavedIt_ShouldSaySoAndClose', async ({
  mount,
  page,
}) => {
  const api = await startUpload(mount, page, { hold: true, drop: false, cut: true });

  api.release();

  await expect(page.getByTestId(componentTestIds.toast)).toContainText('Saved Ship it lean');
  await expect(page.getByTestId(harnessIds.closes)).toHaveText('1');
});
