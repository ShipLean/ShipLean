import { expect, test } from '@playwright/experimental-ct-react';
import { openByPageJson } from './ct/openPrompt';
import { updateWithFiles } from './ct/promptFilesVariants';
import { withPrompt } from './ct/promptVariants';
import { adminPage } from './ct/promptsData';
import { promptsTestIds as ids } from './testIds';

// The longest name a file may have, and a line with nowhere to break.
const longName = `${'recording-clips-'.repeat(4)}for-the-sprint.md`;
const longLine = `@@ -0,0 +1,1 @@\n+${'a'.repeat(200)}\n`;

test('PromptFileChanges_WhenOnAPhone_ShouldNotScrollSideways', async ({ mount, page }) => {
  await page.setViewportSize({ width: 390, height: 844 });
  const long = { name: longName, patch: longLine, added: 1, removed: 0 };
  const pageJson = withPrompt(adminPage, 'sprintDemo', () => ({
    ...updateWithFiles,
    yourFileChanges: [{ ...long, change: 'added' as const }],
    update: {
      ...updateWithFiles.update!,
      fileChanges: [
        { ...long, change: 'changed' as const, needsYou: null },
        { ...long, name: `b-${longName.slice(2)}`, change: 'added' as const, needsYou: null },
      ],
    },
  }));
  await openByPageJson(mount, page, 'sprintDemo', pageJson);
  const fits = () =>
    page.evaluate(
      () => document.documentElement.scrollWidth <= document.documentElement.clientWidth,
    );
  const panelFits = (testId: string) =>
    page.getByTestId(testId).evaluate((panel) => {
      const right = panel.getBoundingClientRect().right;
      return [...panel.querySelectorAll('span')].every(
        (el) => el.getBoundingClientRect().right <= right + 1,
      );
    });

  await page.getByTestId(ids.tabUpdate).click();
  await expect(page.getByTestId(ids.fileChangeRow)).toHaveCount(3);
  expect(await fits()).toBe(true);
  expect(await panelFits(ids.panelUpdate)).toBe(true);

  await page.getByTestId(ids.tabYourChanges).click();
  await expect(page.getByTestId(ids.fileChangeDiff)).toBeVisible();
  expect(await fits()).toBe(true);
  expect(await panelFits(ids.panelYourChanges)).toBe(true);
});
