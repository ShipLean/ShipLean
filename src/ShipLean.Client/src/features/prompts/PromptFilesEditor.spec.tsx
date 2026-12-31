import { expect, test } from '@playwright/experimental-ct-react';
import type { MountResult } from '@playwright/experimental-ct-react';
import type { Page } from 'playwright';
import type { PromptDto, PromptSaveDto, PromptsPageDto } from '@shiplean/core/api/prompts';
import { openByPageJson } from './ct/openPrompt';
import {
  builtInWithFiles,
  customFiles,
  customFilesPage,
  customWithFiles,
  filesHistory,
  updateFilesPage,
  updateWithFiles,
  updateWithMergedProblem,
} from './ct/promptFilesVariants';
import { adminPage } from './ct/promptsData';
import { withPrompt } from './ct/promptVariants';
import { promptsTestIds as ids } from './testIds';

type Mount = Parameters<Parameters<typeof test>[2]>[0]['mount'];
type Refusal = { status: number; field?: string; message: string };

const pageWith = (prompt: PromptDto) => withPrompt(adminPage, 'sprintDemo', () => prompt);
const builtInPage = pageWith(builtInWithFiles);
const plainPage = pageWith({ ...builtInWithFiles, builtInFiles: [] });

/** Opens the editor of the sprint demo and records what it saves. */
async function edit(
  mount: Mount,
  page: Page,
  served: PromptsPageDto | (() => PromptsPageDto) = customFilesPage,
  refusal?: Refusal,
) {
  const posts: PromptSaveDto[] = [];
  const json = typeof served === 'function' ? served : () => served;
  await page.route('**/api/projects/*/usage/prompt-customize-opened', (route) =>
    route.fulfill({ status: 204 }),
  );
  await page.route('**/api/projects/*/prompts/sprintDemo/history', (route) =>
    route.fulfill({ json: filesHistory }),
  );
  await page.route('**/api/projects/*/prompts/sprintDemo/versions', (route) => {
    posts.push(route.request().postDataJSON() as PromptSaveDto);
    return refusal === undefined
      ? route.fulfill({ status: 201, json: { key: 'sprintDemo', status: 'custom' } })
      : route.fulfill({
          status: refusal.status,
          json: {
            code: refusal.status === 409 ? 'conflict' : 'validation',
            error: refusal.message,
            field: refusal.field,
          },
        });
  });
  await openByPageJson(mount, page, 'sprintDemo', json());
  // Registered after the helper's own route, so a test can change what a refetch gets.
  await page.route('**/api/projects/*/prompts', (route) => route.fulfill({ json: json() }));
  const sprintDemo = json()
    .stages.flatMap((stage) => stage.prompts)
    .find((prompt) => prompt.key === 'sprintDemo')!;
  if (sprintDemo.status === 'builtInUpdated') {
    await page.getByTestId(ids.tabUpdate).click();
    await page.getByTestId(ids.updateApplyEdit).click();
  } else {
    await page.getByTestId(sprintDemo.custom ? ids.actionEdit : ids.actionCustomize).click();
  }
  await expect(page.getByTestId(ids.editor)).toBeVisible();
  return posts;
}

const rows = (page: Page) => page.getByTestId(ids.fileRow);
const row = (page: Page, name: string) =>
  rows(page).filter({ has: page.getByTestId(ids.fileName).filter({ hasText: name }) });
const openFile = (page: Page, name: string) => row(page, name).getByTestId(ids.fileToggle).click();
const box = (page: Page) => page.getByTestId(`${ids.fileTextEditor}-text`);
const save = (page: Page) => page.getByTestId(ids.editorSave);
const keep = (page: Page) => page.getByTestId(ids.fileKeep);

/** Clicks into the open file and types once the editor has drawn its caret. */
async function type(page: Page, text: string) {
  const target: ReturnType<MountResult['getByTestId']> = box(page);
  const hasCaret = () =>
    target.evaluate(
      (element) => (element.getRootNode() as ShadowRoot).querySelector('[data-caret]') !== null,
    );
  await target.click();
  await expect.poll(hasCaret).toBe(true);
  await page.keyboard.press('Control+End');
  await expect.poll(hasCaret).toBe(true);
  await page.keyboard.insertText(text);
}

async function addFile(page: Page, name: string, text: string) {
  await page.getByTestId(ids.filesAdd).click();
  await expect(page.getByTestId(ids.fileNameInput)).toBeFocused();
  await page.keyboard.type(name);
  await type(page, text);
}

const sent = (files: readonly { name: string; text: string }[]) =>
  files.map(({ name, text }) => ({ name, text }));

test('Editor_WhenAFileIsAdded_ShouldSaveItWithTheText', async ({ mount, page }) => {
  const posts = await edit(mount, page);
  await expect(page.getByTestId(ids.filesCount)).toContainText('4 of 20.');
  await expect(save(page)).toBeDisabled();

  await addFile(page, 'notes.md', 'Read me.');

  await expect(page.getByTestId(ids.filesCount)).toContainText('5 of 20.');
  await expect(page.getByTestId(ids.fileSizeMeter)).toHaveAttribute('aria-valuenow', '8');
  await save(page).click();
  await expect.poll(() => posts.length).toBe(1);
  expect(posts[0]).toEqual({
    text: customWithFiles.custom!.text,
    note: '',
    source: 'editor',
    files: [...sent(customFiles), { name: 'notes.md', text: 'Read me.' }],
    basedOn: 'v3',
  });
});

test('Editor_WhenAFileIsRenamed_ShouldKeepItsText', async ({ mount, page }) => {
  const posts = await edit(mount, page);
  await openFile(page, 'stage.py');
  await expect(box(page)).toContainText('import base64');
  await expect(page.getByTestId(ids.fileLanguage).nth(2)).toHaveText('Python');

  await page.getByTestId(ids.fileNameInput).fill('stage.sh');

  await expect(box(page)).toContainText('import base64');
  await expect(page.getByTestId(ids.fileLanguage).nth(2)).toHaveText('Shell');
  await save(page).click();
  await expect.poll(() => posts.length).toBe(1);
  expect(posts[0]!.files![2]).toEqual({ name: 'stage.sh', text: customFiles[2]!.text });
});

test('Editor_WhenAFileIsRemoved_ShouldLeaveItOut', async ({ mount, page }) => {
  const posts = await edit(mount, page);
  await row(page, 'scenes.md').getByTestId(ids.fileRemove).click();

  await expect(rows(page)).toHaveCount(3);
  await save(page).click();
  await expect.poll(() => posts.length).toBe(1);
  expect(posts[0]!.files).toEqual(sent(customFiles.filter((f) => f.name !== 'scenes.md')));
});

test('Editor_WhenTwoNamesMatchIgnoringCase_ShouldStopTheSave', async ({ mount, page }) => {
  await edit(mount, page);
  await addFile(page, 'Recording-Clips.md', 'Again.');

  await expect(page.getByTestId(ids.fileNameError)).toHaveText(
    'There is already a file called recording-clips.md.',
  );
  await expect(page.getByTestId(ids.editorSaveError)).toHaveText('Fix the file name to save.');
  await expect(save(page)).toBeDisabled();

  await page.getByTestId(ids.fileNameInput).fill('clips-again.md');
  await expect(save(page)).toBeEnabled();
});

test('Editor_WhenANameOrTextIsEmpty_ShouldStopTheSave', async ({ mount, page }) => {
  await edit(mount, page);
  await page.getByTestId(ids.filesAdd).click();

  await expect(page.getByTestId(ids.fileNameInput)).toBeFocused();
  await expect(page.getByTestId(ids.fileNameError)).toHaveCount(0);
  await expect(save(page)).toBeDisabled();
  await page.keyboard.press('Control+s');
  await expect(page.getByTestId(ids.fileNameError)).toHaveText('Give the file a name.');
  await expect(page.getByTestId(ids.fileNameInput)).toHaveAccessibleDescription(
    'Give the file a name.',
  );
  await page.getByTestId(ids.fileNameInput).fill('notes.md');
  await expect(page.getByTestId(ids.editorSaveError)).toHaveText(
    'Write the content of notes.md to save.',
  );
  await expect(save(page)).toBeDisabled();
});

test('Editor_WhenAFileIsOverTheLimit_ShouldStopTheSave', async ({ mount, page }) => {
  await edit(mount, page, {
    ...customFilesPage,
    rules: { ...customFilesPage.rules, maxFileBytes: 12_600 },
  });
  await openFile(page, 'stage.py');
  await type(page, 'x = 1234567');

  await expect(page.getByTestId(ids.fileSizeOver)).toContainText('too large to save');
  await expect(save(page)).toBeDisabled();
});

test('Editor_WhenAFileHoldsABlank_ShouldWarnAndSave', async ({ mount, page }) => {
  const posts = await edit(mount, page);
  await addFile(page, 'branding.md', 'Fetch it first: {{logo_block}}');

  await expect(page.getByTestId(ids.fileBlankWarning)).toHaveText(
    'ShipLean doesn’t fill in {{logo_block}} in a file. Keep it in the prompt’s text.',
  );
  await save(page).click();
  await expect.poll(() => posts.length).toBe(1);
});

test('Editor_WhenOnlyAFileChanged_ShouldAskBeforeLeaving', async ({ mount, page }) => {
  await edit(mount, page);
  await row(page, 'scenes.md').getByTestId(ids.fileRemove).click();

  await page.getByTestId(ids.editorCancel).click();

  await expect(page.getByTestId(ids.editorLeaveDialog)).toBeVisible();
});

test('Editor_WhenTheServerRefusesAFile_ShouldOpenIt', async ({ mount, page }) => {
  await edit(mount, page, customFilesPage, {
    status: 400,
    field: 'files[2]',
    message: 'stage.py holds a NUL character.',
  });
  await row(page, 'scenes.md').getByTestId(ids.fileRemove).click();
  await openFile(page, 'recording-clips.md');

  // scenes.md is gone, so the third file sent is the fourth one opened with.
  await save(page).click();

  await expect(page.getByTestId(ids.fileNameInput)).toHaveValue('audio-and-assembly.md');
  await expect(page.getByTestId(ids.fileNameError)).toHaveText('stage.py holds a NUL character.');
  await expect(page.getByTestId(ids.editorSaveError)).toHaveCount(0);
});

test('Editor_WhenTheWholeListIsRefused_ShouldSayItUnderTheList', async ({ mount, page }) => {
  await edit(mount, page, customFilesPage, {
    status: 400,
    field: 'files',
    message: 'Too much in the files.',
  });
  await row(page, 'scenes.md').getByTestId(ids.fileRemove).click();

  await save(page).click();

  await expect(page.getByTestId(ids.filesSection).getByTestId(ids.editorSaveError)).toHaveText(
    'Too much in the files.',
  );
  await expect(page.getByTestId(ids.editorFooter).getByTestId(ids.editorSaveError)).toHaveCount(0);
});

test('Editor_WhenSomeoneSavedFirst_ShouldKeepTheDraft', async ({ mount, page }) => {
  await edit(mount, page, customFilesPage, { status: 409, message: 'It is now v4.' });
  await addFile(page, 'notes.md', 'Mine.');

  await save(page).click();

  await expect(page.getByTestId(ids.editorSaveError)).toHaveText('It is now v4.');
  await expect(rows(page)).toHaveCount(5);
  await expect(box(page)).toContainText('Mine.');
});

test('Editor_WhenThePageRefetchesWhileEditing_ShouldSendTheRefsItOpenedWith', async ({
  mount,
  page,
}) => {
  let served = customFilesPage;
  const posts = await edit(mount, page, () => served);
  await row(page, 'scenes.md').getByTestId(ids.fileRemove).click();
  served = pageWith({ ...customWithFiles, inUseRef: 'v9', name: 'Sprint demo, again' });

  const refetched = page.waitForResponse('**/api/projects/*/prompts');
  await page.evaluate(() => window.dispatchEvent(new Event('visibilitychange')));
  await refetched;
  await expect(page.getByTestId(ids.detailName)).toHaveText('Sprint demo, again');

  await save(page).click();
  await expect.poll(() => posts.length).toBe(1);
  expect(posts[0]!.basedOn).toBe('v3');
});

test('Editor_WhenAFileHasConflictMarks_ShouldStopTheSave', async ({ mount, page }) => {
  const [first, ...rest] = updateWithFiles.update!.mergedFiles;
  await edit(
    mount,
    page,
    pageWith({
      ...updateWithFiles,
      update: {
        ...updateWithFiles.update!,
        fileChanges: [
          {
            ...updateWithFiles.update!.fileChanges[0]!,
            name: first!.name,
            needsYou: 'bothChanged',
          },
        ],
        mergedFiles: [
          { ...first!, text: '<<<<<<< yours\na\n=======\nb\n>>>>>>> built-in\n' },
          ...rest,
        ],
      },
    }),
  );

  await expect(row(page, first!.name).getByTestId(ids.fileNeedsYouChip)).toHaveText('Needs you');
  await expect(page.getByTestId(ids.editorSaveError)).toHaveText(
    `Fix the conflict marks in ${first!.name} to save.`,
  );
  await expect(save(page)).toBeDisabled();
});

test('Editor_WhenAnUpdatePutAFileBack_ShouldWaitForAChoice', async ({ mount, page }) => {
  const posts = await edit(mount, page, updateFilesPage);
  const putBack = row(page, 'phone-frames.md');
  await expect(putBack).toContainText('You removed this file and the built-in changed it.');
  await expect(save(page)).toBeDisabled();

  await keep(page).click();

  await expect(putBack.getByTestId(ids.fileNeedsYouChip)).toHaveCount(0);
  await save(page).click();
  await expect.poll(() => posts.length).toBe(1);
  expect(posts[0]!.files).toEqual(sent(updateWithFiles.update!.mergedFiles));
  expect(posts[0]!.builtIn).toBe(updateWithFiles.builtInRef);
  expect(posts[0]!.basedOn).toBe('v3');
});

test('Editor_WhenTheBuiltInRemovedAChangedFile_ShouldWaitForAChoice', async ({ mount, page }) => {
  const stage = { ...updateWithFiles.update!.fileChanges[0]!, name: 'stage.py' };
  const posts = await edit(
    mount,
    page,
    pageWith({
      ...updateWithFiles,
      update: {
        ...updateWithFiles.update!,
        fileChanges: [{ ...stage, change: 'removed', needsYou: 'builtInRemoved' }],
      },
    }),
  );
  const removed = row(page, 'stage.py');
  await expect(removed).toContainText('The built-in removed this file and you changed it.');
  await expect(save(page)).toBeDisabled();

  await removed.getByTestId(ids.fileRemove).click();

  await save(page).click();
  await expect.poll(() => posts.length).toBe(1);
  expect(posts[0]!.files!.map((f) => f.name)).not.toContain('stage.py');
});

test('Editor_WhenAMergeHasTooManyFiles_ShouldStopTheSave', async ({ mount, page }) => {
  await edit(mount, page, pageWith(updateWithMergedProblem));

  await keep(page).click();

  await expect(rows(page)).toHaveCount(21);
  await expect(page.getByTestId(ids.editorSaveError)).toHaveText(
    'A prompt has at most 20 files. Remove 1 to save.',
  );
  await expect(page.getByTestId(ids.filesAdd)).toBeDisabled();
  await expect(save(page)).toBeDisabled();

  await row(page, 'results.md').getByTestId(ids.fileRemove).click();
  await expect(save(page)).toBeEnabled();
});

test('Editor_WhenOpenedFromAnUpdate_ShouldHoldTheMergedFiles', async ({ mount, page }) => {
  await edit(mount, page, updateFilesPage);

  await expect(page.getByTestId(ids.fileName)).toHaveText(
    updateWithFiles.update!.mergedFiles.map((f) => f.name),
  );
});

test('Editor_WhenFilesDiffer_ShouldShowThemInChanges', async ({ mount, page }) => {
  await edit(mount, page);
  // Against the built-in custom v3 started from: stage.py is added, one file changed, one gone, and the text.
  await expect(page.getByTestId(ids.editorTabChanges)).toContainText(' in 4 files');
  await page.getByTestId(ids.editorTabChanges).click();

  await expect(page.getByTestId(ids.fileChangeName)).toHaveText([
    'recording-clips.md',
    'stage.py',
    'code-and-diagrams.md',
  ]);
  await expect(page.getByTestId(ids.fileChangeKind)).toHaveText(['Changed', 'Added', 'Removed']);
  await expect(
    page.getByTestId(ids.fileChangeDiff).nth(1).getByTestId(ids.diffLine).first(),
  ).toContainText('import base64');
});

test('Editor_WhenTheCustomVersionChangedFiles_ShouldCountThemOnYourChanges', async ({
  mount,
  page,
}) => {
  await openByPageJson(mount, page, 'sprintDemo', customFilesPage);
  await page.route('**/api/projects/*/prompts/sprintDemo/history', (route) =>
    route.fulfill({ json: filesHistory }),
  );

  await expect(page.getByTestId(ids.tabYourChanges)).toContainText('+214 −61');
});

test('Editor_WhenThereAreNoFiles_ShouldSaveAsToday', async ({ mount, page }) => {
  const posts = await edit(mount, page, plainPage);
  await expect(page.getByTestId(ids.filesCount)).toContainText('0 of 20.');
  await expect(rows(page)).toHaveCount(0);
  await expect(page.getByTestId(ids.editorTabChanges)).toHaveText(/\+0 −0$/);
  await expect(save(page)).toBeDisabled();

  await page.getByTestId(ids.editorText).fill('# Changed\n');
  await save(page).click();

  await expect.poll(() => posts.length).toBe(1);
  expect(posts[0]).toEqual({
    text: '# Changed\n',
    note: '',
    source: 'editor',
    files: [],
    basedOn: builtInPage.stages.flatMap((s) => s.prompts).find((p) => p.key === 'sprintDemo')!
      .inUseRef,
  });
});

test('Editor_WhenSavedRightAfterTyping_ShouldSendTheLastKeys', async ({ mount, page }) => {
  const posts = await edit(mount, page);
  await addFile(page, 'notes.md', 'Hello');

  await page.keyboard.type(' LAST');
  await page.keyboard.press('Control+s');

  await expect.poll(() => posts.length).toBe(1);
  expect(posts[0]!.files!.at(-1)).toEqual({ name: 'notes.md', text: 'Hello LAST' });
});

test('Editor_WhenTheRefusedLastFileIsReplaced_ShouldNotShowItsRefusal', async ({ mount, page }) => {
  await edit(mount, page, customFilesPage, {
    status: 400,
    field: 'files[2]',
    message: 'audio-and-assembly.md holds a NUL character.',
  });
  await row(page, 'scenes.md').getByTestId(ids.fileRemove).click();
  await save(page).click();
  await expect(page.getByTestId(ids.fileNameError)).toBeVisible();

  await rows(page).last().getByTestId(ids.fileRemove).click();
  await page.getByTestId(ids.filesAdd).click();

  await expect(page.getByTestId(ids.fileNameInput)).toBeFocused();
  await expect(page.getByTestId(ids.fileNameError)).toHaveCount(0);
});

test('Editor_WhenANewFileIsRemovedAndAnotherAdded_ShouldFocusItsName', async ({ mount, page }) => {
  await edit(mount, page);
  await page.getByTestId(ids.filesAdd).click();
  await rows(page).last().getByTestId(ids.fileRemove).click();

  await page.getByTestId(ids.filesAdd).click();

  await expect(page.getByTestId(ids.fileNameInput)).toBeFocused();
});

test('Editor_WhenTheListIsRefusedOnTheChangesTab_ShouldGoBackAndSayIt', async ({ mount, page }) => {
  await edit(mount, page, customFilesPage, {
    status: 400,
    field: 'files',
    message: 'Too much in the files.',
  });
  await row(page, 'scenes.md').getByTestId(ids.fileRemove).click();
  await page.getByTestId(ids.editorTabChanges).click();

  await page.keyboard.press('Control+s');

  await expect(page.getByTestId(ids.filesSection).getByTestId(ids.editorSaveError)).toHaveText(
    'Too much in the files.',
  );
});

test('Editor_WhenAReloadFails_ShouldKeepTheDraft', async ({ mount, page }) => {
  await edit(mount, page);
  await row(page, 'scenes.md').getByTestId(ids.fileRemove).click();
  await page.route('**/api/projects/*/prompts', (route) => route.fulfill({ status: 500 }));

  const failed = page.waitForResponse('**/api/projects/*/prompts');
  await page.evaluate(() => window.dispatchEvent(new Event('visibilitychange')));
  await failed;
  // Typing after the answer shows the editor is still there.
  await page.getByTestId(ids.editorNote).fill('Still here');

  await expect(page.getByTestId(ids.loadFailed)).toHaveCount(0);
  await expect(rows(page)).toHaveCount(3);
});

test('Editor_WhenFilesAreNamed_ShouldNameTheirButtons', async ({ mount, page }) => {
  await edit(mount, page, updateFilesPage);

  await expect(keep(page)).toHaveAccessibleName('Keep phone-frames.md');
  await expect(rows(page).first().getByTestId(ids.fileRemove)).toHaveAccessibleName(
    'Remove recording-clips.md',
  );
  const keepBox = (await keep(page).boundingBox())!;
  const removeBox = (await row(page, 'phone-frames.md').getByTestId(ids.fileRemove).boundingBox())!;
  expect(Math.abs(keepBox.y - removeBox.y)).toBeLessThan(2);

  await page.getByTestId(ids.filesAdd).click();
  await rows(page).first().getByTestId(ids.fileToggle).click();
  await expect(rows(page).last().getByTestId(ids.fileName)).toHaveAccessibleName(
    'Open the new file',
  );
});

test('Editor_WhenAButtonOrNameGoesAway_ShouldKeepTheFocusInTheList', async ({ mount, page }) => {
  await edit(mount, page, updateFilesPage);
  await row(page, 'stage.py').getByTestId(ids.fileName).press('Enter');
  await expect(page.getByTestId(ids.fileNameInput)).toBeFocused();

  await keep(page).press('Enter');
  await expect(row(page, 'phone-frames.md').getByTestId(ids.fileToggle)).toBeFocused();

  await row(page, 'phone-frames.md').getByTestId(ids.fileRemove).press('Enter');
  await expect(row(page, 'results.md').getByTestId(ids.fileToggle)).toBeFocused();
});

test('Editor_WhenARefusedFileAlsoHasANameProblem_ShouldShowBoth', async ({ mount, page }) => {
  await edit(mount, page, customFilesPage, {
    status: 400,
    field: 'files[0]',
    message: 'This file was refused.',
  });
  await row(page, 'scenes.md').getByTestId(ids.fileRemove).click();
  await save(page).click();
  await expect(page.getByTestId(ids.fileNameError)).toHaveText('This file was refused.');

  await page.getByTestId(ids.fileNameInput).fill('');

  await expect(page.getByTestId(ids.fileNameError)).toHaveText([
    'Give the file a name.',
    'This file was refused.',
  ]);
});

for (const choice of ['youRemoved', 'builtInRemoved'] as const) {
  test(`Editor_WhenTheChoiceLeavesNothingToSave_ShouldSayWhy: ${choice}`, async ({
    mount,
    page,
  }) => {
    // The update's only change is phone-frames.md: what the choice leaves is exactly what is in use.
    const mine = updateWithFiles.custom!.files;
    const [theirs] = updateWithFiles.builtInFiles.filter((f) => f.name === 'phone-frames.md');
    const name = choice === 'youRemoved' ? theirs!.name : mine[0]!.name;
    const change = { ...updateWithFiles.update!.fileChanges[0]!, name, needsYou: choice };
    await edit(
      mount,
      page,
      pageWith({
        ...updateWithFiles,
        update: {
          ...updateWithFiles.update!,
          mergedText: updateWithFiles.custom!.text,
          fileChanges: [change],
          mergedFiles: choice === 'youRemoved' ? [...mine, theirs!] : mine,
        },
      }),
    );

    if (choice === 'youRemoved') await row(page, name).getByTestId(ids.fileRemove).click();
    else await keep(page).click();

    await expect(save(page)).toBeDisabled();
    await expect(page.getByTestId(ids.editorSaveError)).toHaveText(
      'Nothing differs from your version. Choose “Keep mine as it is” on the Built-in update tab.',
    );
  });
}

test('Editor_WhenARowHasKeep_ShouldLineUpWithTheOthers', async ({ mount, page }) => {
  await edit(mount, page, updateFilesPage);
  const other = rows(page).first();
  const choice = row(page, 'phone-frames.md');
  await expect(keep(page)).toBeVisible();

  for (const part of [ids.fileLanguage, ids.fileSize]) {
    const a = (await other.getByTestId(part).boundingBox())!;
    const b = (await choice.getByTestId(part).boundingBox())!;
    expect(Math.abs(a.x - b.x)).toBeLessThan(1.5);
  }
});

test('Editor_WhenANewFileWithoutANameIsClosed_ShouldSayWhy', async ({ mount, page }) => {
  await edit(mount, page);
  await page.getByTestId(ids.filesAdd).click();
  await expect(page.getByTestId(ids.fileNameError)).toHaveCount(0);

  await rows(page).first().getByTestId(ids.fileToggle).click();

  await expect(rows(page).last().getByTestId(ids.fileNameError)).toBeVisible();
});
