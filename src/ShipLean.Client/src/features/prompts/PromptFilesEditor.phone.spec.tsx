import { expect, test } from '@playwright/experimental-ct-react';
import type { Locator } from 'playwright';
import type { PromptSaveDto } from '@shiplean/core/api/prompts';
import { openByPageJson } from './ct/openPrompt';
import { customFiles, customFilesPage, filesHistory } from './ct/promptFilesVariants';
import { promptsTestIds as ids } from './testIds';

const height = async (target: Locator) => (await target.boundingBox())!.height;

test('Editor_WhenOnAPhone_ShouldAddNameAndTypeAFile', async ({ mount, page }) => {
  expect(page.viewportSize()).toEqual({ width: 390, height: 844 });
  const posts: PromptSaveDto[] = [];
  await page.route('**/api/projects/*/usage/prompt-customize-opened', (route) =>
    route.fulfill({ status: 204 }),
  );
  await page.route('**/api/projects/*/prompts/sprintDemo/history', (route) =>
    route.fulfill({ json: filesHistory }),
  );
  await page.route('**/api/projects/*/prompts/sprintDemo/versions', (route) => {
    posts.push(route.request().postDataJSON() as PromptSaveDto);
    return route.fulfill({ status: 201, json: { key: 'sprintDemo', status: 'custom' } });
  });
  await openByPageJson(mount, page, 'sprintDemo', customFilesPage);
  await page.getByTestId(ids.actionEdit).click();

  await page.getByTestId(ids.filesAdd).click();
  await expect(page.getByTestId(ids.fileNameInput)).toBeFocused();
  await page.keyboard.type('notes.md');
  const box = page.getByTestId(`${ids.fileTextEditor}-text`);
  const hasCaret = () =>
    box.evaluate(
      (element) => (element.getRootNode() as ShadowRoot).querySelector('[data-caret]') !== null,
    );
  await box.click();
  await expect.poll(hasCaret).toBe(true);
  await page.keyboard.insertText('Read me.');

  const added = page.getByTestId(ids.fileRow).last();
  expect(await height(page.getByTestId(ids.filesAdd))).toBeGreaterThanOrEqual(32);
  expect(await height(page.getByTestId(ids.fileNameInput))).toBeGreaterThanOrEqual(32);
  expect(await height(added.getByTestId(ids.fileToggle))).toBeGreaterThanOrEqual(32);
  expect(await height(added.getByTestId(ids.fileRemove))).toBeGreaterThanOrEqual(32);
  const closed = page.getByTestId(ids.fileRow).first();
  expect(await height(closed.getByTestId(ids.fileName))).toBeGreaterThanOrEqual(32);
  await expect(closed.getByTestId(ids.fileLanguage)).toBeHidden();
  // The row is one line: name, then size, then Remove.
  const name = (await closed.getByTestId(ids.fileName).boundingBox())!;
  const size = (await closed.getByTestId(ids.fileSize).boundingBox())!;
  const remove = (await closed.getByTestId(ids.fileRemove).boundingBox())!;
  expect(size.x).toBeGreaterThanOrEqual(name.x + name.width);
  expect(remove.x + remove.width).toBeLessThanOrEqual(390);
  expect(Math.abs(remove.y + remove.height / 2 - (name.y + name.height / 2))).toBeLessThan(4);
  expect(await page.evaluate(() => document.documentElement.scrollWidth)).toBeLessThanOrEqual(390);

  await page.getByTestId(ids.editorSave).click();
  await expect.poll(() => posts.length).toBe(1);
  expect(posts[0]!.files).toEqual([
    ...customFiles.map(({ name, text }) => ({ name, text })),
    { name: 'notes.md', text: 'Read me.' },
  ]);
});
