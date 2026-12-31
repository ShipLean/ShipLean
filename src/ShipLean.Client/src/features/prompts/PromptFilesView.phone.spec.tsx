import { expect, test } from '@playwright/experimental-ct-react';
import { openByPageJson } from './ct/openPrompt';
import { customFilesPage, customWithFiles } from './ct/promptFilesVariants';
import { withPrompt } from './ct/promptVariants';
import { promptsTestIds as ids } from './testIds';

// The longest name a file can have, with nowhere to break, and lines of code wider than the phone.
const long = {
  name: `${'n'.repeat(77)}.py`,
  text: `value = '${'x'.repeat(300)}'\n`,
  bytes: 310,
  sizeLabel: '64 KB',
};

const page390 = withPrompt(customFilesPage, 'sprintDemo', () => ({
  ...customWithFiles,
  custom: { ...customWithFiles.custom!, files: [long, ...customWithFiles.custom!.files] },
}));

test('FilesList_WhenOnAPhone_ShouldNotScrollSideways', async ({ mount, page }) => {
  expect(page.viewportSize()).toEqual({ width: 390, height: 844 });
  await openByPageJson(mount, page, 'sprintDemo', page390);
  const list = page.getByTestId(ids.filesSection);
  // Closed, then with the long file open.
  const fits = async () => {
    expect(await page.evaluate(() => document.documentElement.scrollWidth)).toBeLessThanOrEqual(
      390,
    );
    expect(await list.evaluate((el) => el.scrollWidth - el.clientWidth)).toBe(0);
    const box = (await list.boundingBox())!;
    expect(box.x + box.width).toBeLessThanOrEqual(390);
  };
  await expect(page.getByTestId(ids.fileSize).first()).toBeVisible();
  await fits();

  await page.getByTestId(ids.fileToggle).first().click();
  // The coloured string, once it is drawn: the plain text that stands in until then is gone.
  await expect(page.getByTestId('prompts-file-source-loading')).toHaveCount(0);
  const code = page.getByTestId(ids.fileBody).getByText(/x{300}/);
  await expect(code).toBeVisible();
  await fits();
  const drawn = (await code.boundingBox())!;
  expect(drawn.x + drawn.width).toBeLessThanOrEqual(390);
});

test('FilesList_WhenOnAPhone_ShouldHaveTallRowsAndNoLanguage', async ({ mount, page }) => {
  await openByPageJson(mount, page, 'sprintDemo', customFilesPage);

  for (const toggle of await page.getByTestId(ids.fileToggle).all())
    expect((await toggle.boundingBox())!.height).toBeGreaterThanOrEqual(44);
  await expect(page.getByTestId(ids.fileLanguage).first()).toBeHidden();
  await page.getByTestId(ids.fileToggle).first().click();
  await expect(page.getByTestId(ids.fileBody)).toBeVisible();
  await expect(page.getByTestId(ids.fileCopy)).toBeHidden();
});
