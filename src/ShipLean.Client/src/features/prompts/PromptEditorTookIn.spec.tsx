import type { ReactElement } from 'react';
import { expect, test } from '@playwright/experimental-ct-react';
import type { Page } from 'playwright';
import type { PromptsPageDto } from '@shiplean/core/api/prompts';
import { PromptsHarness } from './ct/PromptsHarness';
import { PROMPTS_OPENED_URL, PROMPTS_URL, adminPage, adminProject } from './ct/promptsData';
import {
  BUILT_IN_REF,
  filesOnlyWaiting,
  newFileWaiting,
  guideOf,
  pausedAndWaiting,
  waitingNamed,
  withPrompt,
} from './ct/promptVariants';
import { promptsTestIds as ids } from './testIds';

// "I have taken in the ShipLean update" in the editor (SHIP-3213, design B1 and B2).

const guidePage = waitingNamed(adminPage);
const guide = guideOf(guidePage);

type Mount = (
  component: ReactElement,
  options: { hooksConfig: { route: string } },
) => Promise<unknown>;

/** The page as it reads after a newer built-in shipped: other refs, a later custom version, nothing waiting. */
const movedOn = (base: PromptsPageDto, key: string) =>
  withPrompt(base, key, (p) => ({
    ...p,
    name: 'Renamed meanwhile',
    builtInRef: 'built-in@99999999',
    inUseRef: 'built-in@99999999',
    custom: { ...p.custom!, number: 5, waiting: null },
  }));

const promptOf = (base: PromptsPageDto, key: string) =>
  base.stages.flatMap((s) => s.prompts).find((p) => p.key === key)!;

// Refetches as a focused tab does, and waits until the renamed page is drawn.
async function refetch(page: Page) {
  const refetched = page.waitForResponse('**/api/projects/*/prompts');
  await page.evaluate(() => window.dispatchEvent(new Event('visibilitychange')));
  await refetched;
  await expect(page.getByTestId(ids.detailName)).toHaveText('Renamed meanwhile');
}

async function load(
  page: Page,
  mount: Mount,
  prompt: string,
  served: () => PromptsPageDto = () => guidePage,
) {
  const posts: unknown[] = [];
  await page.route(PROMPTS_URL, (route) => route.fulfill({ json: served() }));
  await page.route(PROMPTS_OPENED_URL, (route) => route.fulfill({ status: 204 }));
  await page.route('**/api/projects/*/usage/prompt-customize-opened', (route) =>
    route.fulfill({ status: 204 }),
  );
  await page.route('**/api/projects/*/prompts/*/versions', (route) => {
    posts.push(route.request().postDataJSON());
    return route.fulfill({ status: 201, json: { key: prompt, status: 'custom', number: 2 } });
  });
  await mount(<PromptsHarness project={adminProject} />, {
    hooksConfig: { route: `/p/SHIP/ways-of-working?prompt=${prompt}` },
  });
  return posts;
}

async function edit(
  page: Page,
  mount: Mount,
  prompt = 'guide',
  served: () => PromptsPageDto = () => guidePage,
) {
  const posts = await load(page, mount, prompt, served);
  await page.getByTestId(ids.actionEdit).click();
  await expect(page.getByTestId(ids.editorText)).toBeVisible();
  return posts;
}

test('Editor_WhenUpdateWaiting_ShouldShowTheBoxUnticked', async ({ mount, page }) => {
  await edit(page, mount);

  await expect(page.getByTestId(ids.editorTookInTick)).not.toBeChecked();
  await expect(page.getByTestId(ids.editorTookIn)).toContainText(
    'I have taken in the ShipLean update',
  );
  await expect(page.getByTestId(ids.editorTookIn)).toContainText(
    'The built-in changed on 20 Nov. Unticked, your save keeps this prompt in the count. See what changed',
  );
  await expect(page.getByTestId(ids.editorSave)).toBeDisabled();
});

test('Editor_WhenUntickedAndChanged_ShouldSaveWithoutTheBuiltInRef', async ({ mount, page }) => {
  const posts = await edit(page, mount);

  await page.getByTestId(ids.editorText).fill('# Mine\n');
  await page.getByTestId(ids.editorSave).click();

  await expect.poll(() => posts.length).toBe(1);
  expect(posts[0]).toEqual({
    text: '# Mine\n',
    note: '',
    source: 'editor',
    files: guide.custom!.files,
    basedOn: 'v1',
  });
});

test('Editor_WhenNothingWaiting_ShouldShowNoBox', async ({ mount, page }) => {
  await edit(page, mount, 'brief');

  await expect(page.getByTestId(ids.editorSave)).toBeVisible();
  await expect(page.getByTestId(ids.editorTookIn)).toHaveCount(0);
});

test('Editor_WhenApplyAndEdit_ShouldShowNoBox', async ({ mount, page }) => {
  await load(page, mount, 'guide');
  await page.getByTestId(ids.updateReview).click();
  await page.getByTestId(ids.updateApplyEdit).click();

  await expect(page.getByTestId(ids.editorText)).toHaveValue(guide.update!.mergedText);
  await expect(page.getByTestId(ids.editorSave)).toBeVisible();
  await expect(page.getByTestId(ids.editorTookIn)).toHaveCount(0);
});

test('Editor_WhenTicked_ShouldSendTheBuiltInRef', async ({ mount, page }) => {
  const posts = await edit(page, mount);

  await page.getByTestId(ids.editorText).fill('# Mine\n');
  await page.getByTestId(ids.editorTookInTick).check();
  await page.getByTestId(ids.editorSave).click();

  await expect.poll(() => posts.length).toBe(1);
  expect(posts[0]).toMatchObject({ text: '# Mine\n', tookInBuiltIn: BUILT_IN_REF });
  expect(posts[0]).not.toHaveProperty('fromVersion');
});

test('Editor_WhenThePageReloadsUnderIt_ShouldKeepWhatItOpenedWith', async ({ mount, page }) => {
  let served = guidePage;
  const posts = await edit(page, mount, 'guide', () => served);
  served = movedOn(guidePage, 'guide');
  await refetch(page);

  await page.getByTestId(ids.editorTookInTick).check();
  await page.getByTestId(ids.editorSave).click();

  await expect.poll(() => posts.length).toBe(1);
  expect(posts[0]).toMatchObject({ tookInBuiltIn: BUILT_IN_REF });
});

test('Editor_WhenThePageReloadsUnderAPausedEdit_ShouldKeepItsVersionAndRef', async ({
  mount,
  page,
}) => {
  let served = pausedAndWaiting(adminPage);
  const posts = await edit(page, mount, 'issueProposal', () => served);
  served = movedOn(served, 'issueProposal');
  await refetch(page);

  await page.getByTestId(ids.editorTookInTick).check();
  await page.getByTestId(ids.editorSave).click();

  await expect.poll(() => posts.length).toBe(1);
  expect(posts[0]).toMatchObject({
    fromVersion: 1,
    tookInBuiltIn: BUILT_IN_REF,
    basedOn: BUILT_IN_REF,
  });
});

test('Editor_WhenTickedOnThePausedCustom_ShouldSendTheWholeSave', async ({ mount, page }) => {
  const served = pausedAndWaiting(adminPage);
  const custom = promptOf(served, 'issueProposal').custom!;
  const posts = await edit(page, mount, 'issueProposal', () => served);

  await page.getByTestId(ids.editorTookInTick).check();
  await page.getByTestId(ids.editorSave).click();

  await expect.poll(() => posts.length).toBe(1);
  expect(posts[0]).toEqual({
    text: custom.text,
    note: '',
    source: 'editor',
    files: custom.files,
    basedOn: BUILT_IN_REF,
    tookInBuiltIn: BUILT_IN_REF,
    fromVersion: 1,
  });
});

test('Editor_WhenThePausedCustomHasNothingWaiting_ShouldStillSendItsVersion', async ({
  mount,
  page,
}) => {
  const served = withPrompt(pausedAndWaiting(adminPage), 'issueProposal', (p) => ({
    ...p,
    custom: { ...p.custom!, waiting: null },
  }));
  const posts = await edit(page, mount, 'issueProposal', () => served);
  await expect(page.getByTestId(ids.editorSave)).toBeEnabled();
  await expect(page.getByTestId(ids.editorTookIn)).toHaveCount(0);

  await page.getByTestId(ids.editorSave).click();

  await expect.poll(() => posts.length).toBe(1);
  expect(posts[0]).toMatchObject({ fromVersion: 1 });
  expect(posts[0]).not.toHaveProperty('tookInBuiltIn');
});

test('Editor_WhenThePausedCustomWaits_ShouldSayAnUntickedSaveCountsItAgain', async ({
  mount,
  page,
}) => {
  await edit(page, mount, 'issueProposal', () => pausedAndWaiting(adminPage));

  await expect(page.getByTestId(ids.editorTookInSentence)).toHaveText(
    'The built-in changed on 20 Nov. Unticked, your save puts this prompt back in the count.',
  );
});

test('Editor_WhenTheBoxShows_ShouldTieItsSentenceAndNameTheChange', async ({ mount, page }) => {
  await edit(page, mount);
  const see = page.getByTestId(ids.editorTookInSee);
  await expect(page.getByTestId(ids.editorTookInTick)).toHaveAccessibleDescription(
    'The built-in changed on 20 Nov. Unticked, your save keeps this prompt in the count.',
  );
  await expect(see).not.toHaveAttribute('aria-controls');

  await see.click();

  const change = page.getByTestId(ids.editorTookInChange);
  await expect(change).toHaveRole('region');
  await expect(change).toHaveAccessibleName('What changed in the built-in');
  await expect(see).toHaveAttribute('aria-controls', (await change.getAttribute('id'))!);
});

test('Editor_WhenABuiltInFileIsNew_ShouldShowItClosedAsNew', async ({ mount, page }) => {
  await edit(page, mount, 'guide', () => newFileWaiting(guidePage));
  await page.getByTestId(ids.editorTookInSee).click();
  const change = page.getByTestId(ids.editorTookInChange);

  await expect(change.getByTestId(ids.fileChangeKind)).toHaveText('New file');
  await expect(change.getByTestId(ids.fileNeedsYouChip)).toHaveCount(0);
  await expect(change.getByTestId(ids.fileChangeDiff)).toHaveCount(0);
  await change.getByTestId(ids.fileToggle).click();
  await expect(change.getByTestId(ids.fileChangeDiff)).toContainText('new results');
});

test('Editor_WhenTickedWithNothingChanged_ShouldEnableSave', async ({ mount, page }) => {
  const posts = await edit(page, mount);
  await expect(page.getByTestId(ids.editorSave)).toBeDisabled();

  await page.getByTestId(ids.editorTookInTick).check();
  await expect(page.getByTestId(ids.editorSave)).toBeEnabled();
  await page.getByTestId(ids.editorText).press('Control+s');

  await expect.poll(() => posts.length).toBe(1);
  expect(posts[0]).toMatchObject({ text: guide.custom!.text, tookInBuiltIn: BUILT_IN_REF });
});

test('Editor_WhenEditingThePausedCustom_ShouldSendItsVersion', async ({ mount, page }) => {
  const posts = await edit(page, mount, 'issueProposal', () => pausedAndWaiting(adminPage));
  await expect(page.getByTestId(ids.editorTookInTick)).not.toBeChecked();

  // The paused text differs from the built-in in use, so it saves as it is.
  await page.getByTestId(ids.editorSave).click();

  await expect.poll(() => posts.length).toBe(1);
  expect(posts[0]).toMatchObject({ fromVersion: 1, basedOn: BUILT_IN_REF });
  expect(posts[0]).not.toHaveProperty('tookInBuiltIn');
});

test('Editor_WhenTickedOnTheBuiltInsOwnText_ShouldKeepSaveOff', async ({ mount, page }) => {
  const served = pausedAndWaiting(adminPage);
  const proposal = served.stages.flatMap((s) => s.prompts).find((p) => p.key === 'issueProposal')!;
  await edit(page, mount, 'issueProposal', () => served);
  await page.getByTestId(ids.editorTookInTick).check();
  await expect(page.getByTestId(ids.editorSave)).toBeEnabled();

  await page.getByTestId(ids.editorText).fill(proposal.builtInText);

  await expect(page.getByTestId(ids.editorSave)).toBeDisabled();
});

test('Editor_WhenSeeWhatChanged_ShouldKeepTheEdits', async ({ mount, page }) => {
  await edit(page, mount);
  await page.getByTestId(ids.editorText).fill('# Mine\n');
  await page.getByTestId(ids.editorNote).fill('Merged by hand');
  await page.getByTestId(ids.filesAdd).click();
  await page.getByTestId(ids.fileNameInput).fill('notes.md');
  await page.getByTestId(ids.editorTookInTick).check();
  await expect(page.getByTestId(ids.editorTookInChange)).toHaveCount(0);

  await page.getByTestId(ids.editorTookInSee).click();

  await expect(page.getByTestId(ids.editorTookInDiff)).toContainText('line three, reworded');
  await expect(page.getByTestId(ids.editorText)).toHaveValue('# Mine\n');
  await expect(page.getByTestId(ids.editorNote)).toHaveValue('Merged by hand');
  await expect(page.getByTestId(ids.fileNameInput)).toHaveValue('notes.md');
  await expect(page.getByTestId(ids.editorTookInTick)).toBeChecked();

  await page.getByTestId(ids.editorTookInSee).click();
  await expect(page.getByTestId(ids.editorTookInChange)).toHaveCount(0);
});

test('Editor_WhenOnlyFilesChanged_ShouldShowThem', async ({ mount, page }) => {
  await edit(page, mount, 'guide', () => filesOnlyWaiting(guidePage));

  await page.getByTestId(ids.editorTookInSee).click();

  const change = page.getByTestId(ids.editorTookInChange);
  await expect(change.getByTestId(ids.fileChangeName)).toHaveText(['results.md']);
  await expect(change.getByTestId(ids.fileChangeDiff)).toContainText('new results');
  await expect(page.getByTestId(ids.editorTookInDiff)).toHaveCount(0);
});

test('Editor_WhenRefusedAsOutOfDate_ShouldShowWhyAndKeepTheDraft', async ({ mount, page }) => {
  await edit(page, mount);
  const message = 'The built-in has changed since you opened the editor.';
  await page.route('**/api/projects/*/prompts/guide/versions', (route) =>
    route.fulfill({ status: 409, json: { code: 'conflict', error: message } }),
  );

  await page.getByTestId(ids.editorText).fill('# Mine\n');
  await page.getByTestId(ids.editorTookInTick).check();
  await page.getByTestId(ids.editorSave).click();

  await expect(page.getByTestId(ids.editorSaveError)).toHaveText(message);
  await expect(page.getByTestId(ids.editorText)).toHaveValue('# Mine\n');
  await expect(page.getByTestId(ids.editorTookInTick)).toBeChecked();
});
