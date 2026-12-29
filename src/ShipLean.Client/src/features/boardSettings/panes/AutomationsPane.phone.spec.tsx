import { expect, test } from '@playwright/experimental-ct-react';
import { touchTestIds } from '../../../touch/testIds';
import { BoardSettingsDialog } from '../BoardSettingsDialog';
import {
  automationsBoard,
  PROJECT_ID,
  projectSettings,
  severalFroms,
  story,
  toRef,
} from '../ct/boardSettingsFixtures';
import { stubBoard } from '../ct/stubBoard';
import { boardSettingsTestIds as ids } from '../testIds';

test('AutomationsPane_WhenOpenedOnAPhone_ShouldChooseInASheet', async ({ mount, page }) => {
  const puts = await stubBoard(
    page,
    automationsBoard('stories', [severalFroms('t1', [story.new], story.active)]),
  );
  await page.route(`**/api/projects/${PROJECT_ID}/settings`, (route) =>
    route.fulfill({ json: projectSettings }),
  );
  await mount(
    <BoardSettingsDialog
      projectId={PROJECT_ID}
      level="stories"
      section="automations"
      onSectionChange={() => undefined}
      onClose={() => undefined}
    />,
  );

  await page.getByTestId(ids.transitionChangeFrom).tap();
  const sheet = page.getByTestId(touchTestIds.sheet);
  await expect(sheet.getByTestId(touchTestIds.sheetTitle)).toHaveText('From');
  const idea = sheet.getByTestId(ids.transitionFromOption).filter({ hasText: /^Idea/ });
  expect((await idea.boundingBox())?.height).toBeGreaterThanOrEqual(32);
  await idea.tap();
  await expect(idea.getByRole('checkbox')).toBeChecked();
  await sheet.getByTestId(ids.transitionFromDone).tap();
  await expect(sheet).toHaveCount(0);
  await expect(page.getByTestId(ids.transitionLabel)).toHaveText('Story · New, Idea → Active');

  // nothing pushes the pane wider than the screen
  const row = await page.getByTestId(ids.transitionRow).boundingBox();
  expect((row?.x ?? 0) + (row?.width ?? 0)).toBeLessThanOrEqual(390);

  await page.getByTestId(touchTestIds.saveBarSave).tap();
  await expect.poll(() => puts.length).toBe(1);
  expect(puts[0].settings.transitions[0].froms).toEqual([toRef(story.new), toRef(story.idea)]);
});
