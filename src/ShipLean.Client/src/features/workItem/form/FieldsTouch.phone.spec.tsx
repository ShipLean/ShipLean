import { expect, test } from '@playwright/experimental-ct-react';
import { stubSprintsOff } from '../../shell/shellFixtures';
import { touchTestIds } from '../../../touch/testIds';
import { story } from '../ct/fixtures';
import { stubApi } from '../ct/stubApi';
import { WorkItemFormHarness } from '../ct/WorkItemFormHarness';
import { workItemTestIds as ids } from '../testIds';

// The fields block and its pickers on the CT phone project (390×844, SHIP-714 D5/D6, SHIP-805 C4/C5). Sheets are
// portalled to the body, so they are found on the page, not under the mounted form.

const route = { hooksConfig: { route: '/p/SHIP/items/SHIP-141' } };

const boxOf = async (locator: {
  boundingBox(): Promise<{ x: number; y: number; width: number; height: number } | null>;
}) => (await locator.boundingBox())!;

test('FieldsStrip_WhenTouch_ShouldLayOutTwoColumnTiles', async ({ mount, page }) => {
  await stubApi(page, story);
  const screen = await mount(<WorkItemFormHarness itemKey="SHIP-141" />, route);
  const fields = screen.getByTestId(ids.fields);
  const tile = (field: string) => fields.locator(`[data-field="${field}"]`);
  await expect(screen.getByTestId(ids.sprint)).toHaveValue('sp24');

  const strip = await boxOf(fields);
  const state = await boxOf(tile('state'));
  const assignee = await boxOf(tile('assignee'));
  const sprint = await boxOf(tile('sprint'));
  const points = await boxOf(tile('points'));
  // State | Assignee, then Sprint | Story points: two columns of half the width each.
  expect(assignee.y).toBe(state.y);
  expect(assignee.x).toBeGreaterThan(state.x + state.width - 2);
  expect(state.width).toBeGreaterThan(strip.width / 2 - 4);
  expect(sprint.y).toBeGreaterThan(state.y);
  expect(points.y).toBe(sprint.y);
  // Priority, Parent and Tags each take a whole row, in that order.
  let above = sprint.y;
  for (const field of ['priority', 'parent', 'tags']) {
    const box = await boxOf(tile(field));
    expect(box.width, field).toBeGreaterThan(strip.width - 2);
    expect(box.y, field).toBeGreaterThan(above);
    above = box.y;
  }
  // The pickers fill their tile and are touch-sized.
  const button = await boxOf(screen.getByTestId(ids.stateButton));
  expect(button.width).toBeGreaterThan(state.width - 32);
  expect(button.height).toBeGreaterThanOrEqual(32);
});

test('FieldsStrip_WhenTouchAndEpic_ShouldPutTheBoardLinkBesideStoryPoints', async ({
  mount,
  page,
}) => {
  await stubApi(page, { ...story, type: { id: 'epic', name: 'Epic' }, sprint: null });
  const screen = await mount(<WorkItemFormHarness itemKey="SHIP-141" />, route);
  const tile = (field: string) => screen.getByTestId(ids.fields).locator(`[data-field="${field}"]`);
  await expect(screen.getByTestId(ids.featuresBoardLink)).toBeVisible();

  const points = await boxOf(tile('points'));
  const features = await boxOf(tile('features'));
  expect(features.y).toBe(points.y);
  expect(features.height).toBe(points.height);
  expect(features.x).toBeGreaterThan(points.x + points.width - 2);
  expect((await boxOf(tile('priority'))).y).toBeGreaterThan(points.y);
  expect((await boxOf(screen.getByTestId(ids.featuresBoardLink))).height).toBeGreaterThanOrEqual(
    32,
  );
});

for (const type of [
  { id: 'story', name: 'User Story' },
  { id: 'task', name: 'Task' },
] as const) {
  test(`FieldsStrip_WhenTouchAndSprintsOff_ShouldGiveStoryPointsTheWholeRow_${type.id}`, async ({
    mount,
    page,
  }) => {
    await stubApi(page, { ...story, type });
    await stubSprintsOff(page);
    const screen = await mount(<WorkItemFormHarness itemKey="SHIP-141" />, route);
    const fields = screen.getByTestId(ids.fields);
    await expect(screen.getByTestId(ids.points)).toBeVisible();
    await expect(screen.getByTestId(ids.sprint)).toHaveCount(0);

    const strip = await boxOf(fields);
    const points = await boxOf(fields.locator('[data-field="points"]'));
    expect(points.width).toBeGreaterThan(strip.width - 2);
  });
}

test('AssigneeField_WhenTouch_ShouldOpenSheetWithCloseOnRight', async ({ mount, page }) => {
  await stubApi(page, story);
  const screen = await mount(<WorkItemFormHarness itemKey="SHIP-141" />, route);

  await screen.getByTestId(ids.assigneeButton).tap();

  const sheet = page.getByTestId(touchTestIds.sheet);
  await expect(sheet.getByTestId(touchTestIds.sheetTitle)).toHaveText('Assignee');
  const title = await boxOf(sheet.getByTestId(touchTestIds.sheetTitle));
  const close = await boxOf(sheet.getByTestId(touchTestIds.sheetClose));
  expect(close.x).toBeGreaterThan(title.x);
  const options = sheet.getByTestId(ids.assigneeOption);
  await expect(options).toHaveCount(3);
  for (const option of await options.all()) {
    expect((await boxOf(option)).height).toBeGreaterThanOrEqual(32);
  }

  // Picking a value applies it and closes the sheet.
  await options.filter({ hasText: 'Unassigned' }).tap();

  await expect(sheet).toHaveCount(0);
  await expect(screen.getByTestId(ids.assigneeButton)).toContainText('Unassigned');
});

test('SprintField_WhenTouch_ShouldStayNativeSelect', async ({ mount, page }) => {
  await stubApi(page, story);
  const screen = await mount(<WorkItemFormHarness itemKey="SHIP-141" />, route);
  const sprint = screen.getByTestId(ids.sprint);
  await expect(sprint).toHaveValue('sp24');

  expect(await sprint.evaluate((el) => el.tagName)).toBe('SELECT');
  expect(await sprint.evaluate((el) => getComputedStyle(el).fontSize)).toBe('16px');
  expect((await boxOf(sprint)).height).toBeGreaterThanOrEqual(32);
  await sprint.selectOption('');

  await expect(page.getByTestId(touchTestIds.sheet)).toHaveCount(0);
  await expect(sprint).toHaveValue('');
});

test('CriteriaSection_WhenTouch_ShouldShowRemoveWithoutHover', async ({ mount, page }) => {
  await stubApi(page, story);
  const screen = await mount(<WorkItemFormHarness itemKey="SHIP-141" />, route);
  const removes = screen.getByTestId(ids.criterionRemove);
  await expect(removes).toHaveCount(2);

  for (const remove of await removes.all()) {
    await expect(remove).toBeVisible();
    expect(await remove.evaluate((el) => getComputedStyle(el).opacity)).toBe('1');
    const box = await boxOf(remove);
    expect(box.width).toBeGreaterThanOrEqual(32);
    expect(box.height).toBeGreaterThanOrEqual(32);
  }
  const input = screen.getByTestId(ids.criterionInput);
  expect((await boxOf(input)).height).toBeGreaterThanOrEqual(32);

  await removes.first().tap();

  await expect(removes).toHaveCount(1);
});

test('ParentField_WhenTouch_ShouldNotFocusSearchUntilTapped', async ({ mount, page }) => {
  await stubApi(page, story);
  const screen = await mount(<WorkItemFormHarness itemKey="SHIP-141" />, route);

  await screen.getByTestId(ids.parentButton).tap();

  const sheet = page.getByTestId(touchTestIds.sheet);
  await expect(sheet.getByTestId(touchTestIds.sheetTitle)).toHaveText('Parent');
  const search = sheet.getByTestId(ids.parentSearch);
  await expect(search).toBeVisible();
  await expect(search).not.toBeFocused();
  await search.tap();
  await expect(search).toBeFocused();
});

const epic = {
  id: 'e1',
  key: 'SHIP-90',
  type: { id: 'epic' as const, name: 'Epic' },
  title: 'Checkout conversion',
};
const feature = (id: string, key: string, title: string, parent: typeof epic | null) => ({
  ...story,
  id,
  key,
  type: { id: 'feature' as const, name: 'Feature' },
  title,
  parent,
});
const checkout = feature('f101', 'SHIP-101', 'Checkout v2', epic);
const reporting = feature('f103', 'SHIP-103', 'Reporting', null);

test('ItemParentSheet_ShouldGroupByEpicAndMarkTheCurrentParent', async ({ mount, page }) => {
  const parented = {
    ...story,
    parent: { id: checkout.id, key: checkout.key, type: checkout.type, title: checkout.title },
  };
  await stubApi(page, parented, undefined, { byType: { feature: [checkout, reporting] } });
  const screen = await mount(<WorkItemFormHarness itemKey="SHIP-141" />, route);

  await screen.getByTestId(ids.parentButton).tap();

  const sheet = page.getByTestId(touchTestIds.sheet);
  await expect(sheet.getByTestId(touchTestIds.actionSheetGroup)).toHaveText([
    'Checkout conversion',
    'No epic',
  ]);
  const options = sheet.getByTestId(ids.parentOption);
  // No parent, then the two Features; only the current parent is checked.
  await expect(options).toHaveCount(3);
  await expect(options.nth(1)).toHaveAttribute('aria-checked', 'true');
  await expect(options.nth(1)).toContainText('✓');
  await expect(options.nth(2)).toHaveAttribute('aria-checked', 'false');
  await expect(sheet.getByTestId(touchTestIds.actionSheetFooter)).toHaveText(
    'A user story, bug or action item sits under a Feature.',
  );
});

test('TaskParentSheet_ShouldNotGroupUnderANoEpicHeading', async ({ mount, page }) => {
  // A task's parents are stories, bugs and action items; their parent is a Feature, never an Epic, so there is no Epic
  // to group by. Mutation: groupsEpics returns true for every type list: the sheet shows a NO EPIC heading again.
  const parent = (id: string, key: string, title: string) => ({
    ...story,
    id,
    key,
    title,
    parent: { id: checkout.id, key: checkout.key, type: checkout.type, title: checkout.title },
  });
  const task = {
    ...story,
    id: 't1',
    key: 'SHIP-150',
    type: { id: 'task' as const, name: 'Task' },
    title: 'A task',
    parent: null,
    children: [],
  };
  await stubApi(page, task, undefined, {
    byType: {
      story: [parent('s1', 'SHIP-151', 'First story'), parent('s2', 'SHIP-152', 'Second story')],
    },
  });
  const screen = await mount(<WorkItemFormHarness itemKey="SHIP-150" />, {
    hooksConfig: { route: '/p/SHIP/items/SHIP-150' },
  });

  await screen.getByTestId(ids.parentButton).tap();

  const sheet = page.getByTestId(touchTestIds.sheet);
  await expect(sheet.getByTestId(ids.parentOption)).toHaveCount(3);
  await expect(sheet.getByTestId(touchTestIds.actionSheetGroup)).toHaveCount(0);
  await expect(sheet.getByTestId(touchTestIds.actionSheetFooter)).toHaveText(
    'A task sits under a user story, bug or action item.',
  );
});

test('FieldsStrip_WhenTouchAndAnEpicWithSprintsOff_ShouldKeepTheBoardLinkBesideStoryPoints', async ({
  mount,
  page,
}) => {
  await stubApi(page, { ...story, type: { id: 'epic', name: 'Epic' }, sprint: null });
  await stubSprintsOff(page);
  const screen = await mount(<WorkItemFormHarness itemKey="SHIP-141" />, route);
  const tile = (field: string) => screen.getByTestId(ids.fields).locator(`[data-field="${field}"]`);
  await expect(screen.getByTestId(ids.featuresBoardLink)).toBeVisible();

  expect((await boxOf(tile('features'))).y).toBe((await boxOf(tile('points'))).y);
});
