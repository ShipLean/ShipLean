import { expect, test } from '@playwright/experimental-ct-react';
import type { PromptAssembledDto } from '@shiplean/core/api/prompts';
import assembledJson from '../../../../ShipLean.TestSupport/DtoFixtures/prompts/prompt-assembled.json' with { type: 'json' };
import { openByPageJson } from './ct/openPrompt';
import {
  builtInFiles,
  builtInFilesPage,
  customFiles,
  customFilesPage,
  customWithFiles,
  filesAssembled,
} from './ct/promptFilesVariants';
import { withPrompt } from './ct/promptVariants';
import { adminPage } from './ct/promptsData';
import { promptsTestIds as ids } from './testIds';

const demoAssembledUrl = '**/api/projects/*/prompts/sprintDemo/assembled?*';

test('Source_WhenTheBuiltInHasFiles_ShouldListThem', async ({ mount, page }) => {
  await openByPageJson(mount, page, 'sprintDemo', builtInFilesPage);

  await expect(page.getByTestId(ids.filesCount)).toHaveText('5');
  await expect(page.getByTestId(ids.fileName)).toHaveText(builtInFiles.map((f) => f.name));
  await expect(page.getByTestId(ids.fileSize)).toHaveText(builtInFiles.map((f) => f.sizeLabel));
  await expect(page.getByTestId(ids.fileLanguage).first()).toHaveText('Markdown');
  await expect(page.getByTestId(ids.fileBody)).toHaveCount(0);
});

test('Source_WhenACustomVersionIsInUse_ShouldListItsFiles', async ({ mount, page }) => {
  await openByPageJson(mount, page, 'sprintDemo', customFilesPage);

  await expect(page.getByTestId(ids.fileName)).toHaveText(customFiles.map((f) => f.name));
  await expect(page.getByTestId(ids.fileLanguage).nth(2)).toHaveText('Python');
});

test('Source_WhenAFileIsOpened_ShouldCloseTheOther', async ({ mount, page }) => {
  await openByPageJson(mount, page, 'sprintDemo', customFilesPage);
  const toggles = page.getByTestId(ids.fileToggle);

  await toggles.nth(0).click();
  await expect(page.getByTestId(ids.fileBody)).toContainText('## Recording a clip');
  await toggles.nth(2).click();

  await expect(page.getByTestId(ids.fileBody)).toHaveCount(1);
  await expect(page.getByTestId(ids.fileBody)).toContainText('import base64');
  await expect(toggles.nth(0)).toHaveAttribute('aria-expanded', 'false');
  await expect(toggles.nth(2)).toHaveAttribute('aria-expanded', 'true');
  await toggles.nth(2).click();
  await expect(page.getByTestId(ids.fileBody)).toHaveCount(0);
});

test('Source_WhenAFileIsCopied_ShouldCopyItsExactText', async ({ mount, page, context }) => {
  await context.grantPermissions(['clipboard-read', 'clipboard-write']);
  // Blank space at both ends, which a copy must keep.
  const text = '    indented = 1\n\tsecond = 2\n\n';
  const exact = withPrompt(customFilesPage, 'sprintDemo', () => ({
    ...customWithFiles,
    custom: {
      ...customWithFiles.custom!,
      files: [{ name: 'exact.py', text, bytes: text.length, sizeLabel: '0.1 KB' }],
    },
  }));
  await openByPageJson(mount, page, 'sprintDemo', exact);
  await expect(page.getByTestId(ids.fileCopy)).toHaveCount(0);

  await page.getByTestId(ids.fileToggle).click();
  await page.getByTestId(ids.fileCopy).click();

  await expect.poll(() => page.evaluate(() => navigator.clipboard.readText())).toBe(text);
});

test('Source_WhenAMemberReads_ShouldShowNoEditControls', async ({ mount, page }) => {
  await openByPageJson(mount, page, 'sprintDemo', { ...customFilesPage, canEdit: false }, true);

  await page.getByTestId(ids.fileToggle).first().click();

  await expect(page.getByTestId(ids.fileCopy)).toBeVisible();
  for (const control of [
    ids.filesAdd,
    ids.fileRemove,
    ids.fileNameInput,
    ids.fileTextEditor,
  ] as const)
    await expect(page.getByTestId(control)).toHaveCount(0);
  await expect(page.getByTestId(ids.filesSection).getByRole('textbox')).toHaveCount(0);
  // Each row's toggle and the open file's Copy, nothing else.
  await expect(page.getByTestId(ids.filesSection).getByRole('button')).toHaveCount(
    customFiles.length + 1,
  );
});

test('Source_WhenThereAreNoFiles_ShouldShowNoFilesSection', async ({ mount, page }) => {
  await openByPageJson(mount, page, 'sprintDemo', adminPage);

  await expect(page.getByTestId(ids.panelSource).getByTestId(ids.sourceText)).toBeVisible();
  await expect(page.getByTestId(ids.filesSection)).toHaveCount(0);
});

test('Assembled_WhenThereAreFiles_ShouldNumberTheirLayer', async ({ mount, page }) => {
  const ways = (assembledJson as PromptAssembledDto).layers.find(
    (l) => l.kind === 'waysOfWorking',
  )!;
  await page.route(demoAssembledUrl, (route) =>
    route.fulfill({ json: { ...filesAssembled, layers: [...filesAssembled.layers, ways] } }),
  );
  await openByPageJson(mount, page, 'sprintDemo', customFilesPage);
  await page.getByTestId(ids.tabAssembled).click();

  await expect(page.getByTestId(ids.assembledLayerNumber)).toHaveText(['1', '2', '3', '4']);
  await expect(page.getByTestId(ids.assembledIntro)).toContainText('the highlighted layers.');
  const files = page.getByTestId(ids.assembledFiles);
  await expect(files).toContainText('Files, 4');
  await expect(files).toHaveAttribute('data-owned', 'true');
  const border = (testId: string) =>
    page.getByTestId(testId).evaluate((el) => getComputedStyle(el).borderTopColor);
  expect(await border(ids.assembledFiles)).toBe(await border(ids.assembledLayerThis));
  await expect(page.getByTestId(ids.assembledText)).toContainText('`stage.py` (12.3 KB)');
});

test('Assembled_WhenThereAreNone_ShouldLookAsToday', async ({ mount, page }) => {
  await page.route(demoAssembledUrl, (route) => route.fulfill({ json: assembledJson }));
  await openByPageJson(mount, page, 'sprintDemo', adminPage);
  await page.getByTestId(ids.tabAssembled).click();

  await expect(page.getByTestId(ids.assembledLayerNumber)).toHaveText(['1', '2', '2a', '3', '+']);
  await expect(page.getByTestId(ids.assembledFiles)).toHaveCount(0);
  await expect(page.getByTestId(ids.assembledIntro)).toContainText('the highlighted layer.');
});
