import { expect, test } from '@playwright/experimental-ct-react';
import { componentTestIds } from '../../../../components/testIds';
import { demosTestIds as ids } from '../../../demos/testIds';
import { AssetDialog } from './AssetDialog';
import { AssetDialogHarness } from './ct/AssetDialogHarness';
import { harnessIds } from './ct/harnessIds';
import { refusal, stubAssetApi } from './ct/assetStub';
import { adminProject, assets } from './ct/assetsData';

const project = adminProject.id;
const BED = assets.assets[0];
const CINEMATIC = assets.assets[1];
const MB = 1024 * 1024;
const mp3 = (name = 'ship-it-lean.mp3') => ({
  name,
  mimeType: 'audio/mpeg',
  buffer: Buffer.from('ID3 pretend'),
});
const big = (name: string, mimeType: string) => ({
  name,
  mimeType,
  buffer: Buffer.alloc(26 * MB + 100_000),
});

test('Dialog_WhenAdding_ShouldStartWithAFileBoxAndSaveOff', async ({ mount, page }) => {
  await stubAssetApi(page);
  await mount(<AssetDialogHarness projectId={project} assetId={null} />);

  const dialog = page.getByTestId(ids.demoAssetDialog);
  await expect(dialog).toContainText('Add asset');
  await expect(dialog).toContainText('Choose a file, or drop it here.');
  await expect(page.getByTestId(ids.demoAssetSave)).toBeDisabled();
  await expect(page.getByTestId(ids.demoAssetRemove)).toHaveCount(0);
  await expect(dialog).toContainText('When to use it');
  await expect(dialog).toContainText('Source and licence');
  await expect(dialog).toContainText('Agents choose by this note.');
});

test('Dialog_WhenAFileIsChosen_ShouldFillInTheNameAndKindAndAdd', async ({ mount, page }) => {
  const api = await stubAssetApi(page);
  await mount(<AssetDialogHarness projectId={project} assetId={null} />);

  await page.getByTestId(ids.demoAssetFile).setInputFiles(mp3());

  const name = page.getByTestId(ids.demoAssetName);
  await expect(name).toHaveValue('Ship it lean');
  await expect(page.getByTestId(ids.demoAssetKind)).toHaveValue('music');
  await expect(page.getByTestId(ids.demoAssetDialog)).toContainText('ship-it-lean.mp3');
  await page.getByTestId(ids.demoAssetWhen).fill('Calm start.');
  await page.getByTestId(ids.demoAssetSave).click();

  await expect(page.getByTestId(harnessIds.closes)).toHaveText('1');
  await expect(page.getByTestId(ids.demoAssetDialog)).toHaveCount(0);
  expect(api.writes).toHaveLength(1);
  expect(api.writes[0]).toMatchObject({
    method: 'POST',
    fields: { name: 'Ship it lean', kind: 'music', whenToUse: 'Calm start.', source: '' },
    file: { name: 'ship-it-lean.mp3' },
  });
  await expect(page.getByTestId(harnessIds.names)).toContainText('Ship it lean');
});

test('Dialog_WhenTheNameWasTypedFirst_ShouldKeepItWhenAFileIsChosen', async ({ mount, page }) => {
  await stubAssetApi(page);
  await mount(<AssetDialogHarness projectId={project} assetId={null} />);

  await page.getByTestId(ids.demoAssetName).fill('Bed');
  await page.getByTestId(ids.demoAssetKind).selectOption('voice');
  await page.getByTestId(ids.demoAssetFile).setInputFiles(mp3());

  await expect(page.getByTestId(ids.demoAssetDialog)).toContainText('ship-it-lean.mp3');
  await expect(page.getByTestId(ids.demoAssetName)).toHaveValue('Bed');
  await expect(page.getByTestId(ids.demoAssetKind)).toHaveValue('voice');
});

test('Dialog_WhenTheFileHasNoName_ShouldKeepSaveOffUntilThereIsOne', async ({ mount, page }) => {
  await stubAssetApi(page);
  await mount(<AssetDialogHarness projectId={project} assetId={null} />);

  await page.getByTestId(ids.demoAssetFile).setInputFiles(mp3('.mp3'));

  await expect(page.getByTestId(ids.demoAssetKind)).toHaveValue('music');
  await expect(page.getByTestId(ids.demoAssetSave)).toBeDisabled();
  await page.getByTestId(ids.demoAssetName).fill('Bed');
  await expect(page.getByTestId(ids.demoAssetSave)).toBeEnabled();
});

test('Dialog_WhenEditingWithoutAFile_ShouldKeepTheFileAndSaveTheFields', async ({
  mount,
  page,
}) => {
  const api = await stubAssetApi(page);
  await mount(<AssetDialogHarness projectId={project} assetId={BED.id} />);

  const dialog = page.getByTestId(ids.demoAssetDialog);
  await expect(dialog).toContainText('Edit asset');
  await expect(dialog).toContainText('ship-it-lean.mp3');
  await expect(dialog).toContainText('4.4 MB');
  await expect(dialog).toContainText(BED.addedLabel);
  await expect(dialog).toContainText('Replace file');
  await expect(page.getByTestId(ids.demoAssetName)).toHaveValue(BED.name);
  await expect(page.getByTestId(ids.demoAssetKind)).toHaveValue('music');
  await expect(page.getByTestId(ids.demoAssetWhen)).toHaveValue(BED.whenToUse ?? '');
  await expect(page.getByTestId(ids.demoAssetSource)).toHaveValue(BED.source ?? '');
  await expect(page.getByTestId(ids.demoAssetSave)).toBeEnabled();

  await page.getByTestId(ids.demoAssetName).fill('Explainer bed v2');
  await page.getByTestId(ids.demoAssetSave).click();

  await expect(page.getByTestId(harnessIds.closes)).toHaveText('1');
  expect(api.writes).toHaveLength(1);
  expect(api.writes[0]).toMatchObject({
    method: 'PUT',
    path: expect.stringContaining(BED.id),
    fields: { name: 'Explainer bed v2', kind: 'music' },
    file: null,
  });
});

test('Dialog_WhenReplacingTheFile_ShouldKeepTheNameAndNotes', async ({ mount, page }) => {
  const api = await stubAssetApi(page);
  await mount(<AssetDialogHarness projectId={project} assetId={BED.id} />);

  await page.getByTestId(ids.demoAssetFile).setInputFiles(mp3('another-take.mp3'));

  const dialog = page.getByTestId(ids.demoAssetDialog);
  await expect(dialog).toContainText('another-take.mp3');
  await expect(dialog).toContainText('Choose another');
  await expect(dialog).not.toContainText('ship-it-lean.mp3');
  await expect(page.getByTestId(ids.demoAssetName)).toHaveValue(BED.name);
  await expect(page.getByTestId(ids.demoAssetWhen)).toHaveValue(BED.whenToUse ?? '');
  await page.getByTestId(ids.demoAssetSave).click();

  await expect(page.getByTestId(harnessIds.closes)).toHaveText('1');
  expect(api.writes[0]).toMatchObject({
    method: 'PUT',
    fields: { name: BED.name, whenToUse: BED.whenToUse },
    file: { name: 'another-take.mp3' },
  });
});

test('Dialog_WhenAWavIsTooLarge_ShouldSayHowToMakeAnMp3AndSendNothing', async ({ mount, page }) => {
  const api = await stubAssetApi(page);
  await mount(<AssetDialogHarness projectId={project} assetId={null} />);

  await page.getByTestId(ids.demoAssetFile).setInputFiles(big('cinematic-build.wav', 'audio/wav'));

  await expect(page.getByTestId(ids.demoAssetFileError)).toHaveText(
    'An asset can be at most 25 MB. Save the track as an MP3 and try again.',
  );
  const dialog = page.getByTestId(ids.demoAssetDialog);
  await expect(dialog).toContainText('cinematic-build.wav');
  await expect(dialog).toContainText('Choose another');
  await expect(page.getByTestId(ids.demoAssetName)).toHaveValue('Cinematic build');
  await expect(page.getByTestId(ids.demoAssetSave)).toBeDisabled();
  expect(api.writes).toHaveLength(0);
});

test('Dialog_WhenAnMp4IsTooLarge_ShouldOnlyGiveTheLimit', async ({ mount, page }) => {
  await stubAssetApi(page);
  await mount(<AssetDialogHarness projectId={project} assetId={null} />);

  await page.getByTestId(ids.demoAssetFile).setInputFiles(big('board-drag.mp4', 'video/mp4'));

  await expect(page.getByTestId(ids.demoAssetFileError)).toHaveText(
    'An asset can be at most 25 MB.',
  );
  await expect(page.getByTestId(ids.demoAssetKind)).toHaveValue('clip');
});

test('Dialog_WhenAnotherFileIsChosenAfterTooLarge_ShouldClearTheRefusal', async ({
  mount,
  page,
}) => {
  await stubAssetApi(page);
  await mount(<AssetDialogHarness projectId={project} assetId={null} />);
  await page.getByTestId(ids.demoAssetFile).setInputFiles(big('a.wav', 'audio/wav'));
  await expect(page.getByTestId(ids.demoAssetFileError)).toBeVisible();

  await page.getByTestId(ids.demoAssetFile).setInputFiles(mp3('b.mp3'));

  await expect(page.getByTestId(ids.demoAssetFileError)).toHaveCount(0);
  await expect(page.getByTestId(ids.demoAssetSave)).toBeEnabled();
});

test('Dialog_WhenTheServerRefusesTheFile_ShouldShowItInTheBoxAndAcceptTheSameFileAgain', async ({
  mount,
  page,
}) => {
  let refuse = true;
  await stubAssetApi(page, {
    refuse: () =>
      refuse ? refusal(400, 'An asset can be at most 25 MB.', 'validation', 'file') : undefined,
  });
  await mount(<AssetDialogHarness projectId={project} assetId={null} />);
  const input = page.getByTestId(ids.demoAssetFile);
  await input.setInputFiles(mp3());
  await page.getByTestId(ids.demoAssetSave).click();

  await expect(page.getByTestId(ids.demoAssetFileError)).toHaveText(
    'An asset can be at most 25 MB.',
  );
  await expect(input).toBeFocused();
  await expect(page.getByTestId(ids.demoAssetSave)).toBeDisabled();

  // A file input reports a change only when its value changes: it is emptied after each pick.
  await expect(input).toHaveValue('');
  refuse = false;
  await input.setInputFiles(mp3());

  await expect(page.getByTestId(ids.demoAssetFileError)).toHaveCount(0);
  await expect(page.getByTestId(ids.demoAssetSave)).toBeEnabled();
});

const NAME_USED =
  'This project already has an asset with that name. Choose another name, or replace its file instead.';

test('Dialog_WhenTheNameIsInUse_ShouldShowTheSentenceUnderName', async ({ mount, page }) => {
  await stubAssetApi(page, { refuse: () => refusal(409, NAME_USED, 'conflict', 'name') });
  await mount(<AssetDialogHarness projectId={project} assetId={null} />);
  await page.getByTestId(ids.demoAssetFile).setInputFiles(mp3());
  await page.getByTestId(ids.demoAssetName).fill(CINEMATIC.name);
  await page.getByTestId(ids.demoAssetKind).selectOption('voice');
  await page.getByTestId(ids.demoAssetWhen).fill('Typed note');
  await page.getByTestId(ids.demoAssetSource).fill('Typed source');

  await page.getByTestId(ids.demoAssetSave).click();

  await expect(page.getByTestId(ids.demoAssetNameError)).toHaveText(NAME_USED);
  await expect(page.getByTestId(ids.demoAssetName)).toBeFocused();
  await expect(page.getByTestId(ids.demoAssetName)).toHaveValue(CINEMATIC.name);
  await expect(page.getByTestId(ids.demoAssetKind)).toHaveValue('voice');
  await expect(page.getByTestId(ids.demoAssetWhen)).toHaveValue('Typed note');
  await expect(page.getByTestId(ids.demoAssetSource)).toHaveValue('Typed source');
  await expect(page.getByTestId(ids.demoAssetDialog)).toContainText('ship-it-lean.mp3');
  await expect(page.getByTestId(ids.demoAssetError)).toHaveCount(0);

  await page.getByTestId(ids.demoAssetName).pressSequentially('2');
  await expect(page.getByTestId(ids.demoAssetNameError)).toHaveCount(0);
});

test('Dialog_WhenTheNoteIsRefused_ShouldShowItUnderTheNoteAndFocusIt', async ({ mount, page }) => {
  await stubAssetApi(page, {
    refuse: () =>
      refusal(400, 'When to use it can be at most 500 characters.', 'validation', 'whenToUse'),
  });
  await mount(<AssetDialogHarness projectId={project} assetId={BED.id} />);

  await page.getByTestId(ids.demoAssetSave).click();

  await expect(page.getByTestId(ids.demoAssetError)).toHaveText(
    'When to use it can be at most 500 characters.',
  );
  await expect(page.getByTestId(ids.demoAssetWhen)).toBeFocused();
  await expect(page.getByTestId(ids.demoAssetWhen)).toHaveValue(BED.whenToUse ?? '');
  await expect(page.getByTestId(ids.demoAssetWhen)).toHaveAttribute('aria-invalid', 'true');
});

test('Dialog_WhenTheSourceIsRefused_ShouldShowItUnderTheSource', async ({ mount, page }) => {
  await stubAssetApi(page, {
    refuse: () =>
      refusal(400, 'Source and licence can be at most 300 characters.', 'validation', 'source'),
  });
  await mount(<AssetDialogHarness projectId={project} assetId={BED.id} />);

  await page.getByTestId(ids.demoAssetSave).click();

  await expect(page.getByTestId(ids.demoAssetError)).toHaveText(
    'Source and licence can be at most 300 characters.',
  );
  await expect(page.getByTestId(ids.demoAssetSource)).toBeFocused();
});

test('Dialog_WhenTheKindIsRefused_ShouldShowItUnderTheKind', async ({ mount, page }) => {
  await stubAssetApi(page, {
    refuse: () =>
      refusal(
        400,
        'Pick a kind: music, voice, logo, image, font, clip or other.',
        'validation',
        'kind',
      ),
  });
  await mount(<AssetDialogHarness projectId={project} assetId={BED.id} />);

  await page.getByTestId(ids.demoAssetSave).click();

  await expect(page.getByTestId(ids.demoAssetError)).toContainText('Pick a kind');
  await expect(page.getByTestId(ids.demoAssetKind)).toBeFocused();
});

test('Dialog_WhenARefusalHasNoField_ShouldShowItAboveTheButtonsAndClearItWhenTyping', async ({
  mount,
  page,
}) => {
  await stubAssetApi(page, {
    refuse: () => refusal(500, 'Something broke on the server.', 'internal_error'),
  });
  await mount(<AssetDialogHarness projectId={project} assetId={BED.id} />);

  await page.getByTestId(ids.demoAssetSave).click();

  const error = page.getByTestId(ids.demoAssetError);
  await expect(error).toHaveText('Something broke on the server.');
  await expect(error).toHaveAttribute('role', 'alert');
  await expect(page.getByTestId(ids.demoAssetNameError)).toHaveCount(0);
  await expect(page.getByTestId(ids.demoAssetName)).toHaveValue(BED.name);
  await page.getByTestId(ids.demoAssetSource).pressSequentially('x');
  await expect(error).toHaveCount(0);
});

test('Dialog_WhenSomeoneElseRemovedTheAsset_ShouldSaySoReadTheSettingsAndStayOpen', async ({
  mount,
  page,
}) => {
  const api = await stubAssetApi(page, {
    refuse: (write) =>
      write.method === 'PUT' ? refusal(404, 'That asset does not exist.', 'not_found') : undefined,
  });
  await mount(<AssetDialogHarness projectId={project} assetId={BED.id} />);
  await expect(page.getByTestId(ids.demoAssetDialog)).toBeVisible();
  const readsBefore = api.reads();
  await page.getByTestId(ids.demoAssetWhen).fill('My new note');

  await page.getByTestId(ids.demoAssetSave).click();

  await expect(page.getByTestId(ids.demoAssetError)).toContainText('That asset does not exist.');
  await expect(page.getByTestId(ids.demoAssetError)).toContainText('removed');
  await expect(page.getByTestId(ids.demoAssetDialog)).toBeVisible();
  await expect(page.getByTestId(ids.demoAssetWhen)).toHaveValue('My new note');
  await expect.poll(api.reads).toBeGreaterThan(readsBefore);
  await expect(page.getByTestId(harnessIds.closes)).toHaveText('0');
});

test('Dialog_WhenTheListChangesWhileOpen_ShouldKeepWhatWasTypedAndTheSameAsset', async ({
  mount,
  page,
}) => {
  const api = await stubAssetApi(page);
  await mount(<AssetDialogHarness projectId={project} assetId={CINEMATIC.id} />);
  await page.getByTestId(ids.demoAssetName).fill('My own name');
  await page.getByTestId(ids.demoAssetWhen).fill('Half typed');
  // Someone else renames another asset and the settings are read again.
  api.edit(BED.id, { name: 'Aardvark theme' });
  await page.getByTestId(harnessIds.refresh).dispatchEvent('click');
  await expect(page.getByTestId(harnessIds.names)).toContainText('Aardvark theme');

  await expect(page.getByTestId(ids.demoAssetDialog)).toContainText('cinematic-build.mp3');
  await expect(page.getByTestId(ids.demoAssetName)).toHaveValue('My own name');
  await expect(page.getByTestId(ids.demoAssetWhen)).toHaveValue('Half typed');
});

test('Dialog_WhenSomeoneElseReplacesTheFileWhileOpen_ShouldShowTheNewFileAndKeepTheText', async ({
  mount,
  page,
}) => {
  const api = await stubAssetApi(page);
  await mount(<AssetDialogHarness projectId={project} assetId={BED.id} />);
  await page.getByTestId(ids.demoAssetName).fill('Typed name');
  const other = page.getByTestId(ids.demoAssetDialog);
  await expect(other).toContainText('ship-it-lean.mp3');

  api.edit(BED.id, { fileName: 'second-take.mp3' });
  await page.getByTestId(harnessIds.refresh).dispatchEvent('click');

  await expect(other).toContainText('second-take.mp3');
  await expect(page.getByTestId(ids.demoAssetName)).toHaveValue('Typed name');
});

test('Dialog_WhenRemoving_ShouldCloseShowTheToastAndUndoAfterTheDialogIsGone', async ({
  mount,
  page,
}) => {
  const api = await stubAssetApi(page);
  await mount(<AssetDialogHarness projectId={project} assetId={BED.id} />);

  await page.getByTestId(ids.demoAssetRemove).click();

  await expect(page.getByTestId(ids.demoAssetDialog)).toHaveCount(0);
  await expect(page.getByTestId(harnessIds.closes)).toHaveText('1');
  const toast = page.getByTestId(componentTestIds.toast);
  await expect(toast).toContainText('Removed ShipLean explainer bed');
  expect(api.writes[0]).toMatchObject({ method: 'DELETE', path: expect.stringContaining(BED.id) });
  await expect(page.getByTestId(harnessIds.names)).not.toContainText(BED.name);

  await page.getByTestId(componentTestIds.toastAction).click();

  await expect.poll(() => api.writes.length).toBe(2);
  expect(api.writes[1]).toMatchObject({
    method: 'POST',
    path: expect.stringContaining('/restore'),
  });
  await expect(page.getByTestId(harnessIds.names)).toContainText(BED.name);
});

test('Dialog_WhenUndoIsRefused_ShouldShowTheServersReasonInAToast', async ({ mount, page }) => {
  await stubAssetApi(page, {
    refuse: (write) =>
      write.path.endsWith('/restore') ? refusal(409, NAME_USED, 'conflict', 'name') : undefined,
  });
  await mount(<AssetDialogHarness projectId={project} assetId={BED.id} />);
  await page.getByTestId(ids.demoAssetRemove).click();
  await expect(page.getByTestId(ids.demoAssetDialog)).toHaveCount(0);

  await page.getByTestId(componentTestIds.toastAction).click();

  const refused = page.getByTestId(componentTestIds.toast).filter({ hasText: NAME_USED });
  await expect(refused).toBeVisible();
  await expect(refused).toHaveAttribute('data-tone', 'danger');
});

test('Dialog_WhenRemoveIsRefused_ShouldStayOpenWithTheReason', async ({ mount, page }) => {
  await stubAssetApi(page, {
    refuse: (write) =>
      write.method === 'DELETE'
        ? refusal(404, 'That asset does not exist.', 'not_found')
        : undefined,
  });
  await mount(<AssetDialogHarness projectId={project} assetId={BED.id} />);

  await page.getByTestId(ids.demoAssetRemove).click();

  await expect(page.getByTestId(ids.demoAssetError)).toContainText('That asset does not exist.');
  await expect(page.getByTestId(ids.demoAssetDialog)).toBeVisible();
  await expect(page.getByTestId(componentTestIds.toast)).toHaveCount(0);
});

test('Dialog_WhenCancelled_ShouldCloseWithoutSendingAnything', async ({ mount, page }) => {
  const api = await stubAssetApi(page);
  await mount(<AssetDialogHarness projectId={project} assetId={BED.id} />);
  await page.getByTestId(ids.demoAssetName).fill('Changed');

  await page.getByTestId(ids.demoAssetCancel).click();

  await expect(page.getByTestId(harnessIds.closes)).toHaveText('1');
  expect(api.writes).toHaveLength(0);
});

test('Dialog_WhenAskedForADoubleClickOnSave_ShouldSendOnce', async ({ mount, page }) => {
  const api = await stubAssetApi(page, { hold: true });
  await mount(<AssetDialogHarness projectId={project} assetId={BED.id} />);

  await page.getByTestId(ids.demoAssetSave).dblclick();

  await expect.poll(() => api.writes.length).toBe(1);
  await expect(page.getByTestId(ids.demoAssetSave)).toBeDisabled();
  api.release();
  await expect(page.getByTestId(harnessIds.closes)).toHaveText('1');
  expect(api.writes).toHaveLength(1);
});

// A drop on the dialog's file part. The event bubbles from the input to the box that takes drops.
async function dropFile(page: import('playwright').Page, name: string) {
  const transfer = await page.evaluateHandle((fileName) => {
    const data = new DataTransfer();
    data.items.add(new File(['bytes'], fileName, { type: 'audio/mpeg' }));
    return data;
  }, name);
  await page.getByTestId(ids.demoAssetFile).dispatchEvent('drop', { dataTransfer: transfer });
}

test('Dialog_WhenReplacingAMusicFileWithAPicture_ShouldKeepTheNameKindAndNotes', async ({
  mount,
  page,
}) => {
  const api = await stubAssetApi(page);
  await mount(<AssetDialogHarness projectId={project} assetId={BED.id} />);

  await page.getByTestId(ids.demoAssetFile).setInputFiles({
    name: 'cover.png',
    mimeType: 'image/png',
    buffer: Buffer.from('png'),
  });

  await expect(page.getByTestId(ids.demoAssetDialog)).toContainText('cover.png');
  await expect(page.getByTestId(ids.demoAssetName)).toHaveValue(BED.name);
  await expect(page.getByTestId(ids.demoAssetKind)).toHaveValue('music');
  await page.getByTestId(ids.demoAssetSave).click();
  await expect(page.getByTestId(harnessIds.closes)).toHaveText('1');
  expect(api.writes[0]).toMatchObject({
    method: 'PUT',
    fields: {
      name: BED.name,
      kind: 'music',
      whenToUse: BED.whenToUse,
      source: BED.source,
    },
    file: { name: 'cover.png' },
  });
});

test('Dialog_WhenASecondFileIsChosenOnAdd_ShouldGuessAgainWhileNothingWasChanged', async ({
  mount,
  page,
}) => {
  await stubAssetApi(page);
  await mount(<AssetDialogHarness projectId={project} assetId={null} />);
  await page.getByTestId(ids.demoAssetFile).setInputFiles(mp3());
  await expect(page.getByTestId(ids.demoAssetName)).toHaveValue('Ship it lean');

  await page.getByTestId(ids.demoAssetFile).setInputFiles({
    name: 'end-card.png',
    mimeType: 'image/png',
    buffer: Buffer.from('png'),
  });

  await expect(page.getByTestId(ids.demoAssetName)).toHaveValue('End card');
  await expect(page.getByTestId(ids.demoAssetKind)).toHaveValue('image');
});

test('Dialog_WhenASecondFileIsChosenAfterTheKindWasChanged_ShouldGuessTheNameAndKeepTheKind', async ({
  mount,
  page,
}) => {
  await stubAssetApi(page);
  await mount(<AssetDialogHarness projectId={project} assetId={null} />);
  await page.getByTestId(ids.demoAssetFile).setInputFiles(mp3());
  await page.getByTestId(ids.demoAssetKind).selectOption('voice');

  await page.getByTestId(ids.demoAssetFile).setInputFiles({
    name: 'end-card.png',
    mimeType: 'image/png',
    buffer: Buffer.from('png'),
  });

  await expect(page.getByTestId(ids.demoAssetName)).toHaveValue('End card');
  await expect(page.getByTestId(ids.demoAssetKind)).toHaveValue('voice');
});

test('Dialog_WhenASecondFileIsChosenAfterTheNameWasChanged_ShouldKeepTheNameAndGuessTheKind', async ({
  mount,
  page,
}) => {
  await stubAssetApi(page);
  await mount(<AssetDialogHarness projectId={project} assetId={null} />);
  await page.getByTestId(ids.demoAssetFile).setInputFiles(mp3());
  await page.getByTestId(ids.demoAssetName).fill('My own name');

  await page.getByTestId(ids.demoAssetFile).setInputFiles({
    name: 'end-card.png',
    mimeType: 'image/png',
    buffer: Buffer.from('png'),
  });

  await expect(page.getByTestId(ids.demoAssetName)).toHaveValue('My own name');
  await expect(page.getByTestId(ids.demoAssetKind)).toHaveValue('image');
});

// A small limit keeps the files small: the check is the same at any size.
const SMALL = { ...assets, maxBytes: MB };
const sized = (name: string, mimeType: string, bytes: number) => ({
  name,
  mimeType,
  buffer: Buffer.alloc(bytes, 1),
});

test('Dialog_WhenTheFileIsExactlyTheLimit_ShouldAllowIt', async ({ mount, page }) => {
  await stubAssetApi(page, { list: SMALL });
  await mount(<AssetDialogHarness projectId={project} assetId={null} />);

  await page.getByTestId(ids.demoAssetFile).setInputFiles(sized('bed.wav', 'audio/wav', MB));

  await expect(page.getByTestId(ids.demoAssetDialog)).toContainText('bed.wav');
  await expect(page.getByTestId(ids.demoAssetFileError)).toHaveCount(0);
  await expect(page.getByTestId(ids.demoAssetSave)).toBeEnabled();
});

test('Dialog_WhenTheFileIsOneByteOverTheLimit_ShouldRefuseIt', async ({ mount, page }) => {
  const api = await stubAssetApi(page, { list: SMALL });
  await mount(<AssetDialogHarness projectId={project} assetId={null} />);

  await page.getByTestId(ids.demoAssetFile).setInputFiles(sized('bed.wav', 'audio/wav', MB + 1));

  await expect(page.getByTestId(ids.demoAssetFileError)).toHaveText(
    'An asset can be at most 1 MB. Save the track as an MP3 and try again.',
  );
  await expect(page.getByTestId(ids.demoAssetSave)).toBeDisabled();
  expect(api.writes).toHaveLength(0);
});

test('Dialog_WhenAnMp3IsOverTheLimit_ShouldNotAdviseSavingAnMp3', async ({ mount, page }) => {
  await stubAssetApi(page, { list: SMALL });
  await mount(<AssetDialogHarness projectId={project} assetId={null} />);

  await page.getByTestId(ids.demoAssetFile).setInputFiles(sized('bed.mp3', 'audio/mpeg', MB + 1));

  await expect(page.getByTestId(ids.demoAssetFileError)).toHaveText(
    'An asset can be at most 1 MB.',
  );
});

test('Dialog_WhenTheFileIsRefused_ShouldLinkTheFileInputToTheRefusal', async ({ mount, page }) => {
  await stubAssetApi(page, { list: SMALL });
  await mount(<AssetDialogHarness projectId={project} assetId={null} />);
  const input = page.getByTestId(ids.demoAssetFile);
  await expect(input).not.toHaveAttribute('aria-invalid', 'true');

  await input.setInputFiles(sized('bed.mp3', 'audio/mpeg', MB + 1));

  await expect(input).toHaveAttribute('aria-invalid', 'true');
  await expect(input).toHaveAccessibleDescription('An asset can be at most 1 MB.');
});

test('Dialog_WhenAFileIsDroppedOnAnIdleDialog_ShouldChooseIt', async ({ mount, page }) => {
  await stubAssetApi(page);
  await mount(<AssetDialogHarness projectId={project} assetId={null} />);

  await dropFile(page, 'dropped-bed.mp3');

  await expect(page.getByTestId(ids.demoAssetDialog)).toContainText('dropped-bed.mp3');
  await expect(page.getByTestId(ids.demoAssetName)).toHaveValue('Dropped bed');
});

test('Dialog_WhileSavingWithoutAFile_ShouldLockTheFileInputAndIgnoreADrop', async ({
  mount,
  page,
}) => {
  const api = await stubAssetApi(page, { hold: true });
  await mount(<AssetDialogHarness projectId={project} assetId={BED.id} />);
  await expect(page.getByTestId(ids.demoAssetFile)).toBeEnabled();
  await page.getByTestId(ids.demoAssetSave).click();
  await expect.poll(() => api.writes.length).toBe(1);

  await expect(page.getByTestId(ids.demoAssetFile)).toBeDisabled();
  await dropFile(page, 'dropped-bed.mp3');

  await expect(page.getByTestId(ids.demoAssetDialog)).not.toContainText('dropped-bed.mp3');
  await expect(page.getByTestId(ids.demoAssetDialog)).toContainText('ship-it-lean.mp3');
});

test('Dialog_WhileRemoving_ShouldLockTheFileInputAndIgnoreADrop', async ({ mount, page }) => {
  const api = await stubAssetApi(page, { hold: true });
  await mount(<AssetDialogHarness projectId={project} assetId={BED.id} />);
  await page.getByTestId(ids.demoAssetRemove).click();
  await expect.poll(() => api.writes.length).toBe(1);

  await expect(page.getByTestId(ids.demoAssetFile)).toBeDisabled();
  await dropFile(page, 'dropped-bed.mp3');

  await expect(page.getByTestId(ids.demoAssetDialog)).not.toContainText('dropped-bed.mp3');
});

test('Dialog_WhenRemoveIsClickedTwiceInOneTask_ShouldSendOneDelete', async ({ mount, page }) => {
  const api = await stubAssetApi(page, { hold: true });
  await mount(<AssetDialogHarness projectId={project} assetId={BED.id} />);

  await page.getByTestId(ids.demoAssetRemove).evaluate((button: HTMLElement) => {
    button.click();
    button.click();
  });

  await expect.poll(() => api.writes.length).toBe(1);
  api.release();
  await expect(page.getByTestId(harnessIds.closes)).toHaveText('1');
  expect(api.writes.map((write) => write.method)).toEqual(['DELETE']);
});

test('Dialog_WhenUndoIsClickedTwiceInOneTask_ShouldRestoreOnce', async ({ mount, page }) => {
  const api = await stubAssetApi(page);
  await mount(<AssetDialogHarness projectId={project} assetId={BED.id} />);
  await page.getByTestId(ids.demoAssetRemove).click();
  await expect(page.getByTestId(harnessIds.names)).not.toContainText(BED.name);

  await page.getByTestId(componentTestIds.toastAction).evaluate((button: HTMLElement) => {
    button.click();
    button.click();
  });

  await expect(page.getByTestId(harnessIds.names)).toContainText(BED.name);
  expect(api.writes.map((write) => write.method)).toEqual(['DELETE', 'POST']);
});

test('Dialog_WhenRemoveFinishesAfterTheDialogWasClosed_ShouldCloseOnlyOnce', async ({
  mount,
  page,
}) => {
  const api = await stubAssetApi(page, { hold: true });
  await mount(<AssetDialogHarness projectId={project} assetId={BED.id} />);
  await page.getByTestId(ids.demoAssetRemove).click();
  await expect.poll(() => api.writes.length).toBe(1);
  await page.getByTestId(ids.demoAssetCancel).click();
  await expect(page.getByTestId(harnessIds.closes)).toHaveText('1');

  api.release();

  await expect(page.getByTestId(componentTestIds.toast)).toContainText(`Removed ${BED.name}`);
  await expect(page.getByTestId(harnessIds.closes)).toHaveText('1');
});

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
