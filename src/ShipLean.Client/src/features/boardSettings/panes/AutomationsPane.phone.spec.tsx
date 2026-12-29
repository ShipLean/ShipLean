import { expect, test } from '@playwright/experimental-ct-react';
import { touchTestIds } from '../../../touch/testIds';
import { BoardSettingsDialog } from '../BoardSettingsDialog';
import {
  automationsBoard,
  boardWithStoryStates,
  PROJECT_ID,
  projectSettings,
  severalFroms,
  story,
  storyStates,
  toRef,
} from '../ct/boardSettingsFixtures';
import { stubBoard } from '../ct/stubBoard';
import { boardSettingsTestIds as ids } from '../testIds';

const dialog = (
  <BoardSettingsDialog
    projectId={PROJECT_ID}
    level="stories"
    section="automations"
    onSectionChange={() => undefined}
    onClose={() => undefined}
  />
);

test('AutomationsPane_WhenOpenedOnAPhone_ShouldChooseInASheet', async ({ mount, page }) => {
  const puts = await stubBoard(
    page,
    automationsBoard('stories', [severalFroms('t1', [story.new], story.active)]),
  );
  await page.route(`**/api/projects/${PROJECT_ID}/settings`, (route) =>
    route.fulfill({ json: projectSettings }),
  );
  await mount(dialog);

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

test('FromStatesPicker_WhenShownOnAPhone_ShouldLookLikeTheFieldsBesideIt', async ({
  mount,
  page,
}) => {
  await stubBoard(
    page,
    automationsBoard('stories', [severalFroms('t1', [story.new], story.active)]),
  );
  await mount(dialog);

  const fontSize = (id: string) =>
    page.getByTestId(id).evaluate((element) => getComputedStyle(element).fontSize);
  const size = await fontSize(ids.transitionAddType);
  expect(await fontSize(ids.transitionAddTo)).toBe(size);
  await expect.poll(() => fontSize(ids.transitionAddFrom)).toBe(size);
  // A drawn chevron, as a select has, not a text triangle.
  const caret = page.getByTestId(ids.transitionAddFromCaret);
  await expect.poll(() => caret.evaluate((element) => element.tagName)).toBe('svg');
});

const manyStates = storyStates(Array.from({ length: 13 }, (_, index) => `State ${index}`));

test('FromStatesPicker_WhenATickIsRefusedInALongSheet_ShouldShowWhyInView', async ({
  mount,
  page,
}) => {
  await stubBoard(
    page,
    boardWithStoryStates(manyStates, [
      severalFroms('t1', [manyStates[0]], manyStates[12]),
      severalFroms('t2', [manyStates[1]], manyStates[12]),
    ]),
  );
  await mount(dialog);

  await page.getByTestId(ids.transitionChangeFrom).nth(1).tap();
  const sheet = page.getByTestId(touchTestIds.sheet);
  const first = sheet.getByTestId(ids.transitionFromOption).filter({ hasText: /^State 0$/ });
  await first.tap();
  await expect(first.getByRole('checkbox')).not.toBeChecked();
  await expect(sheet.getByRole('alert')).toBeInViewport({ ratio: 1 });
});

const endless = 'Waiting for the customer to confirm the delivery address and the invoice number';

test('FromStatesPicker_WhenAStateNameIsVeryLongOnAPhone_ShouldStayInsideTheRowAndSheet', async ({
  mount,
  page,
}) => {
  const states = storyStates([endless, 'Active']);
  await stubBoard(page, boardWithStoryStates(states, [severalFroms('t1', [states[0]], states[1])]));
  await mount(dialog);

  const row = page.getByTestId(ids.transitionRow);
  const card = await row.boundingBox();
  const chip = await row.getByTitle(endless).boundingBox();
  expect((chip?.x ?? 0) + (chip?.width ?? 0)).toBeLessThanOrEqual(
    (card?.x ?? 0) + (card?.width ?? 0),
  );
  expect((card?.x ?? 0) + (card?.width ?? 0)).toBeLessThanOrEqual(390);
  // nor does the add form's To list, which holds the same names
  for (const control of [ids.transitionAddTo, ids.transitionAddFrom]) {
    const box = await page.getByTestId(control).boundingBox();
    expect((box?.x ?? 0) + (box?.width ?? 0)).toBeLessThanOrEqual(390);
  }

  await page.getByTestId(ids.transitionChangeFrom).tap();
  const sheet = page.getByTestId(touchTestIds.sheet);
  await expect(sheet.getByTitle(endless)).toHaveText(endless);
  const body = sheet.getByTestId(touchTestIds.sheetBody);
  expect(await body.evaluate((e) => e.scrollWidth - e.clientWidth)).toBe(0);
});
