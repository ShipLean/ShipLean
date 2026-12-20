import type { Page } from 'playwright';
import { expect, test } from '@playwright/experimental-ct-react';
import { componentTestIds } from '../../../../components/testIds';
import { demosTestIds as ids } from '../../../demos/testIds';
import { FileBoxFor } from './ct/FileBoxFor';
import { AssetDialogHarness } from './ct/AssetDialogHarness';
import { harnessIds } from './ct/harnessIds';
import { stubAssetApi, type StubOptions } from './ct/assetStub';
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
  await mount(<FileBoxFor sent={5 * MB} total={8.1 * MB} />);

  const box = page.getByTestId(harnessIds.fileBox);
  await expect(box).toContainText('board-drag-side-by-side.mp4');
  await expect(box).toContainText('5.0 of 8.1 MB');
  await expect(page.getByTestId(ids.demoAssetProgress)).toHaveJSProperty('value', 5 * MB);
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

// `page.route` reports no upload steps: the page's XMLHttpRequest reports the ones a test asks for.
async function reportUploadSteps(page: Page) {
  await page.evaluate(() => {
    const w = window as unknown as {
      lastXhr?: XMLHttpRequest;
      emitProgress?: (loaded: number, total: number) => void;
    };
    const send = XMLHttpRequest.prototype.send;
    XMLHttpRequest.prototype.send = function (body) {
      w.lastXhr = this;
      return send.call(this, body);
    };
    w.emitProgress = (loaded, total) =>
      w.lastXhr!.upload.dispatchEvent(
        new ProgressEvent('progress', { lengthComputable: true, loaded, total }),
      );
  });
}

const emit = (page: Page, loaded: number, total: number) =>
  page.evaluate(
    ([l, t]) =>
      (window as unknown as { emitProgress: (a: number, b: number) => void }).emitProgress(l, t),
    [loaded, total],
  );

test('Upload_WhenTheBrowserReportsSteps_ShouldShowTheNumbersThenSayingSavingWhenEveryByteIsSent', async ({
  mount,
  page,
}) => {
  await reportUploadSteps(page);
  await startUpload(mount, page, { hold: true });
  const dialog = page.getByTestId(ids.demoAssetDialog);

  await emit(page, 150_000, 300_000);
  await expect(dialog).toContainText('146 of 293 KB');
  await expect(dialog).not.toContainText('Saving…');
  await expect(page.getByTestId(ids.demoAssetProgress)).toHaveJSProperty('value', 150_000);

  await emit(page, 300_000, 300_000);
  await expect(dialog).toContainText('Saving…');
  await expect(dialog).not.toContainText('of 293 KB');
});

test('Upload_WhenTheBrowserReportsNoTotal_ShouldUseTheFileSizeForTheBar', async ({
  mount,
  page,
}) => {
  await reportUploadSteps(page);
  await startUpload(mount, page, { hold: true });

  await emit(page, 100_000, 0);

  await expect(page.getByTestId(ids.demoAssetDialog)).toContainText('98 of 293 KB');
  await expect(page.getByTestId(ids.demoAssetProgress)).toHaveJSProperty('max', 300_000);
  await expect(page.getByTestId(ids.demoAssetDialog)).not.toContainText('Saving…');
});

test('Upload_WhenTheFileHasNoBytes_ShouldGoStraightToSavingWithoutABar', async ({
  mount,
  page,
}) => {
  const api = await stubAssetApi(page, { hold: true });
  await mount(<AssetDialogHarness projectId={project} assetId={null} />);
  await page
    .getByTestId(ids.demoAssetFile)
    .setInputFiles({ name: 'empty.mp3', mimeType: 'audio/mpeg', buffer: Buffer.alloc(0) });
  await page.getByTestId(ids.demoAssetSave).click();
  await expect.poll(() => api.writes.length).toBe(1);

  await expect(page.getByTestId(ids.demoAssetDialog)).toContainText('Saving…');
  await expect(page.getByTestId(ids.demoAssetProgress)).toHaveCount(0);
  await expect(page.getByTestId(ids.demoAssetUploadCancel)).toBeVisible();
});

test('Upload_WhenCancelledAndTheServerHadSavedIt_ShouldStayOpenWithEverythingTyped', async ({
  mount,
  page,
}) => {
  const api = await startUpload(mount, page, { hold: true });
  const readsBefore = api.reads();

  await page.getByTestId(ids.demoAssetUploadCancel).click();
  // The fields unlock when focus goes back to the file input. pressSequentially doesn't wait for that itself: keys
  // typed into a locked field are lost.
  await expect(page.getByTestId(ids.demoAssetFile)).toBeFocused();
  await page.getByTestId(ids.demoAssetWhen).pressSequentially(' and more');
  await page.getByTestId(ids.demoAssetSource).fill('Typed after the cancel');

  // The settings read again now hold the saved asset: wait for that read, then look.
  await expect.poll(api.reads).toBeGreaterThan(readsBefore);
  await expect(page.getByTestId(harnessIds.names)).toContainText('Ship it lean');
  const dialog = page.getByTestId(ids.demoAssetDialog);
  await expect(dialog).toBeVisible();
  await expect(dialog).toContainText('ship-it-lean.mp3');
  await expect(page.getByTestId(ids.demoAssetWhen)).toHaveValue('Typed note and more');
  await expect(page.getByTestId(ids.demoAssetSource)).toHaveValue('Typed after the cancel');
  await expect(page.getByTestId(ids.demoAssetName)).toHaveValue('Ship it lean');
  await expect(page.getByTestId(componentTestIds.toast)).toHaveCount(0);
  await expect(page.getByTestId(harnessIds.closes)).toHaveText('0');
});

test('Upload_WhenCancelledWithTheKeyboard_ShouldKeepFocusInTheDialogSoEscapeStillCloses', async ({
  mount,
  page,
}) => {
  await startUpload(mount, page);
  await page.getByTestId(ids.demoAssetUploadCancel).focus();

  await page.keyboard.press('Enter');

  await expect(page.getByTestId(ids.demoAssetProgress)).toHaveCount(0);
  await expect(page.getByTestId(ids.demoAssetFile)).toBeFocused();
  await page.keyboard.press('Escape');
  await expect(page.getByTestId(harnessIds.closes)).toHaveText('1');
});
