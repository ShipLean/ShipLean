import { expect, test } from '@playwright/experimental-ct-react';
import { PROMPT_FILE_NEEDS_YOU, type PromptDto } from '@shiplean/core/api/prompts';
import savedJson from '../../../../ShipLean.TestSupport/DtoFixtures/prompts/prompt-saved.json' with { type: 'json' };
import { openByPageJson } from './ct/openPrompt';
import {
  customFilesPage,
  filesHistory,
  updateWithFiles,
  updateWithMergedProblem,
} from './ct/promptFilesVariants';
import { withPrompt } from './ct/promptVariants';
import { adminPage } from './ct/promptsData';
import { promptsTestIds as ids } from './testIds';

const VERSIONS_URL = '**/api/projects/*/prompts/sprintDemo/versions';
const HISTORY_URL = '**/api/projects/*/prompts/sprintDemo/history';

const pageWith = (prompt: PromptDto) => withPrompt(adminPage, 'sprintDemo', () => prompt);

// No sample update applies cleanly, so this one is made from the one where a file needs you.
const cleanUpdate: PromptDto = {
  ...updateWithFiles,
  update: {
    ...updateWithFiles.update!,
    appliesCleanly: true,
    fileChanges: updateWithFiles.update!.fileChanges.map((f) => ({ ...f, needsYou: null })),
  },
};

test('YourChanges_WhenAFileWasAdded_ShouldShowItsDiff', async ({ mount, page }) => {
  await openByPageJson(mount, page, 'sprintDemo', customFilesPage);
  await page.getByTestId(ids.tabYourChanges).click();

  const rows = page.getByTestId(ids.fileChangeRow);
  await expect(rows.getByTestId(ids.fileChangeName)).toHaveText([
    'Prompt text',
    'stage.py',
    'recording-clips.md',
    'code-and-diagrams.md',
  ]);
  const added = rows.filter({ hasText: 'stage.py' });
  await expect(added.getByTestId(ids.fileChangeKind)).toHaveText('Added');
  await expect(added).toContainText('+198');
  await expect(added.getByTestId(ids.fileChangeDiff).getByTestId(ids.diffLine)).toHaveCount(198);
  const changed = rows.filter({ hasText: 'recording-clips.md' });
  await expect(changed).toContainText('+4 \u221228');
  await expect(changed.getByTestId(ids.fileChangeKind)).toHaveCount(0);
  await expect(rows.first()).toContainText('+12 \u22129');
});

test('YourChanges_WhenAFileWasRemoved_ShouldSaySo', async ({ mount, page }) => {
  await openByPageJson(mount, page, 'sprintDemo', customFilesPage);
  await page.getByTestId(ids.tabYourChanges).click();

  const removed = page.getByTestId(ids.fileChangeRow).filter({ hasText: 'code-and-diagrams.md' });
  await expect(removed.getByTestId(ids.fileChangeKind)).toHaveText('Removed');
  await expect(removed).toContainText('\u221224');
  await expect(removed.getByTestId(ids.fileChangeDiff)).toHaveCount(0);
});

test('YourChanges_WhenOnlyAFileChanged_ShouldNotSayNoChanges', async ({ mount, page }) => {
  const onlyFiles = withPrompt(customFilesPage, 'sprintDemo', (p) => ({
    ...p,
    yourChangesPatch: null,
  }));
  await openByPageJson(mount, page, 'sprintDemo', onlyFiles);
  await page.getByTestId(ids.tabYourChanges).click();

  await expect(page.getByTestId(ids.fileChangeRow)).toHaveCount(3);
  await expect(page.getByTestId(ids.yourChangesEmpty)).toHaveCount(0);
  await expect(page.getByTestId(ids.yourChangesDiff)).toHaveCount(0);
});

test('Update_WhenEverythingAppliesCleanly_ShouldSendTheMergedFiles', async ({ mount, page }) => {
  let body: unknown = null;
  await page.route(VERSIONS_URL, (route) => {
    body = route.request().postDataJSON();
    return route.fulfill({ json: savedJson });
  });
  await openByPageJson(mount, page, 'sprintDemo', pageWith(cleanUpdate));
  await page.getByTestId(ids.tabUpdate).click();

  await expect(page.getByTestId(ids.updateExplainer)).toContainText(
    'The built-in changed on 14 Jan. 4 files apply cleanly.',
  );
  await expect(page.getByTestId(ids.fileNeedsYouChip)).toHaveText(
    Array<string>(4).fill('Applies cleanly'),
  );
  const newFile = page.getByTestId(ids.fileChangeRow).filter({ hasText: 'results.md' });
  await expect(newFile.getByTestId(ids.fileChangeKind)).toHaveText('New file');
  await expect(newFile).toContainText('+38');
  await expect(newFile.getByTestId(ids.fileChangeDiff)).toHaveCount(0);
  await newFile.getByTestId(ids.fileToggle).click();
  await expect(newFile.getByTestId(ids.fileChangeDiff).getByTestId(ids.diffLine)).toHaveCount(38);

  await page.getByTestId(ids.updateApply).click();

  const { custom, update, inUseRef, builtInRef } = cleanUpdate;
  expect(custom).not.toBeNull();
  await expect
    .poll(() => body)
    .toEqual({
      text: update!.mergedText,
      note: 'Applied the 14 Jan built-in change',
      source: 'builtInUpdate',
      files: update!.mergedFiles.map(({ name, text }) => ({ name, text })),
      basedOn: inUseRef,
      builtIn: builtInRef,
    });
});

const sentences = {
  bothChanged:
    'You and the built-in both changed this file. Apply and edit marks the lines to choose between.',
  youRemoved:
    'You removed this file and the built-in changed it. Apply and edit puts it back so you can choose.',
  builtInRemoved:
    'The built-in removed this file and you changed it. Apply and edit keeps yours so you can choose.',
};

for (const needsYou of PROMPT_FILE_NEEDS_YOU) {
  test(`Update_WhenAFileNeedsYou_ShouldNotOfferApply (${needsYou})`, async ({ mount, page }) => {
    const prompt: PromptDto = {
      ...updateWithFiles,
      update: {
        ...updateWithFiles.update!,
        fileChanges: updateWithFiles.update!.fileChanges.map((f) =>
          f.needsYou === null ? f : { ...f, needsYou },
        ),
      },
    };
    await openByPageJson(mount, page, 'sprintDemo', pageWith(prompt));
    await page.getByTestId(ids.tabUpdate).click();

    const row = page.getByTestId(ids.fileChangeRow).filter({ hasText: 'phone-frames.md' });
    await expect(row.getByTestId(ids.fileNeedsYouChip)).toHaveText('Needs you');
    await expect(row).toContainText(sentences[needsYou]);
    await expect(page.getByTestId(ids.updateExplainer)).toContainText(
      '3 files apply cleanly. 1 needs you.',
    );
    await expect(page.getByTestId(ids.updateApplyEdit)).toBeVisible();
    await expect(page.getByTestId(ids.updateApply)).toHaveCount(0);
  });
}

test('Update_WhenTheTextNeedsYou_ShouldSaySoUnderItsHeader', async ({ mount, page }) => {
  const prompt: PromptDto = {
    ...updateWithFiles,
    update: { ...updateWithFiles.update!, textAppliesCleanly: false },
  };
  await openByPageJson(mount, page, 'sprintDemo', pageWith(prompt));
  await page.getByTestId(ids.tabUpdate).click();

  const text = page.getByTestId(ids.fileChangeRow).filter({ hasText: 'Prompt text' });
  await expect(text.getByTestId(ids.updateNeedsMerge)).toHaveText(
    'Conflicts with your changes: Apply and edit to resolve them',
  );
});

test('YourChanges_WhenOnlyTheCapitalsChanged_ShouldSaySo', async ({ mount, page }) => {
  const renamed = withPrompt(customFilesPage, 'sprintDemo', (p) => ({
    ...p,
    yourFileChanges: [
      { name: 'Stage.py', change: 'changed' as const, patch: '', added: 0, removed: 0 },
    ],
  }));
  await openByPageJson(mount, page, 'sprintDemo', renamed);
  await page.getByTestId(ids.tabYourChanges).click();

  const row = page.getByTestId(ids.fileChangeRow).filter({ hasText: 'Stage.py' });
  await expect(row).toContainText('Only the capitals in the name changed.');
  await expect(row.getByTestId(ids.fileChangeDiff)).toHaveCount(0);
});

test('Update_WhenTheMergedFilesAreTooMany_ShouldSaySoAndNotOfferApply', async ({ mount, page }) => {
  // Every file applies cleanly, so only the problem holds Apply back.
  const tooMany: PromptDto = {
    ...updateWithMergedProblem,
    update: {
      ...updateWithMergedProblem.update!,
      fileChanges: cleanUpdate.update!.fileChanges,
    },
  };
  await openByPageJson(mount, page, 'sprintDemo', pageWith(tooMany));
  await page.getByTestId(ids.tabUpdate).click();

  await expect(page.getByTestId(ids.updateExplainer).getByTestId(ids.updateProblem)).toHaveText(
    'A prompt has at most 20 files. Applying this would make 21.',
  );
  await expect(page.getByTestId(ids.updateApplyEdit)).toBeVisible();
  await expect(page.getByTestId(ids.updateApply)).toHaveCount(0);
});

test('History_WhenAVersionChangedFiles_ShouldNameThem', async ({ mount, page }) => {
  await page.route(HISTORY_URL, (route) => route.fulfill({ json: filesHistory }));
  await openByPageJson(mount, page, 'sprintDemo', customFilesPage);
  await page.getByTestId(ids.tabHistory).click();

  await expect(page.getByTestId(ids.historyRowInUse).getByTestId(ids.historyFiles)).toHaveText(
    'stage.py added, scenes.md added, 2 more',
  );
  await expect(page.getByTestId(ids.historyRow).getByTestId(ids.historyFiles)).toHaveText(
    'no files',
  );
});

test('History_WhenTheLabelIsEmpty_ShouldShowNothing', async ({ mount, page }) => {
  const [first, second] = filesHistory.versions;
  await page.route(HISTORY_URL, (route) =>
    route.fulfill({ json: { ...filesHistory, versions: [{ ...first, filesLabel: '' }, second] } }),
  );
  await openByPageJson(mount, page, 'sprintDemo', customFilesPage);
  await page.getByTestId(ids.tabHistory).click();

  await expect(page.getByTestId(ids.historyRow).getByTestId(ids.historyFiles)).toHaveText(
    'no files',
  );
  await expect(page.getByTestId(ids.historyRowInUse).getByTestId(ids.historyFiles)).toHaveCount(0);
});

test('History_WhenThePromptNeverHadFiles_ShouldSayNothingOfThem', async ({ mount, page }) => {
  const [, noFiles] = filesHistory.versions;
  await page.route('**/api/projects/*/prompts/brief/history', (route) =>
    route.fulfill({
      json: { ...filesHistory, key: 'brief', versions: [{ ...noFiles, inUse: true }] },
    }),
  );
  await openByPageJson(mount, page, 'brief');
  await page.getByTestId(ids.tabHistory).click();

  await expect(page.getByTestId(ids.historyRowInUse)).toBeVisible();
  await expect(page.getByTestId(ids.historyFiles)).toHaveCount(0);
});

test('History_WhenAVersionRemovedTheLastFile_ShouldSayWhich', async ({ mount, page }) => {
  const [, noFiles] = filesHistory.versions;
  await page.route('**/api/projects/*/prompts/brief/history', (route) =>
    route.fulfill({
      json: {
        ...filesHistory,
        key: 'brief',
        versions: [{ ...noFiles, inUse: true, filesLabel: 'stage.py removed' }],
      },
    }),
  );
  await openByPageJson(mount, page, 'brief');
  await page.getByTestId(ids.tabHistory).click();

  await expect(page.getByTestId(ids.historyFiles)).toHaveText('stage.py removed');
});
