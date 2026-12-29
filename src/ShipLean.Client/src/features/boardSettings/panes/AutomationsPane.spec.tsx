import { expect, test } from '@playwright/experimental-ct-react';
import type { Page } from 'playwright';
import type { BoardLevel, BoardSettingsDto, BoardSettingsPut } from '@shiplean/core/api/boards';
import type { TransitionJson } from '@shiplean/core/api/persisted';
import { settingsDialogTestIds as dialogIds } from '../../settingsDialog/testIds';
import { BoardSettingsDialog } from '../BoardSettingsDialog';
import {
  automationsBoard as board,
  BOARD_ID,
  boardWithStoryStates,
  CONN_B,
  PROJECT_ID,
  projectSettings,
  severalFroms,
  story,
  storyStates,
  toRef,
  transition,
} from '../ct/boardSettingsFixtures';
import { boardSettingsTestIds as ids } from '../testIds';
import { AutomationsPane } from './AutomationsPane';

interface StubbedRoute {
  request(): { method(): string; postDataJSON(): unknown };
  fulfill(response: { json: unknown; status?: number }): Promise<void>;
}
interface Routable {
  route(url: string, handler: (route: StubbedRoute) => Promise<void>): Promise<unknown>;
}

async function stubProject(page: Routable) {
  await page.route(`**/api/projects/${PROJECT_ID}/settings`, (route) =>
    route.fulfill({ json: projectSettings }),
  );
}

async function stubBoard(page: Routable, dto: BoardSettingsDto): Promise<BoardSettingsPut[]> {
  const puts: BoardSettingsPut[] = [];
  await stubProject(page);
  await page.route(`**/api/projects/${PROJECT_ID}/boards`, (route) =>
    route.fulfill({ json: [{ id: BOARD_ID, level: dto.level, name: dto.level }] }),
  );
  await page.route(`**/api/boards/${BOARD_ID}/settings`, async (route) => {
    if (route.request().method() === 'GET') return route.fulfill({ json: dto });
    const body = route.request().postDataJSON() as BoardSettingsPut;
    puts.push(body);
    return route.fulfill({
      json: { board: { ...dto, settings: body.settings }, mergedSections: [] },
    });
  });
  return puts;
}

const mountDialog = (
  mount: (component: React.JSX.Element) => Promise<unknown>,
  level: BoardLevel,
  section = 'automations',
  onClose: () => void = () => undefined,
) =>
  mount(
    <BoardSettingsDialog
      projectId={PROJECT_ID}
      level={level}
      section={section}
      onSectionChange={() => undefined}
      onClose={onClose}
    />,
  );

const option = (page: Page, name: string) =>
  page.getByTestId(ids.transitionFromOption).filter({ hasText: new RegExp(`^${name}`) });
const box = (page: Page, name: string) => option(page, name).getByRole('checkbox');
const anyBox = (page: Page) => page.getByTestId(ids.transitionFromAny).getByRole('checkbox');
const fromButton = (page: Page) => page.getByTestId(ids.transitionAddFrom);

// Ticks or unticks states in the add form's From list, then closes it.
async function toggleFrom(page: Page, ...names: string[]) {
  await fromButton(page).click();
  for (const name of names) await option(page, name).click();
  await page.keyboard.press('Escape');
}

const save = async (page: Page, puts: BoardSettingsPut[]) => {
  await page.getByTestId(dialogIds.save).click();
  await expect.poll(() => puts.length).toBe(1);
  return puts[0].settings.transitions;
};

test('AutomationsPane_WhenEpicsBoard_ShouldHaveNoTabAndFallBackToColumns', async ({
  mount,
  page,
}) => {
  await stubBoard(page, board('epics'));
  await mountDialog(mount, 'epics');
  await expect(page.getByTestId(`${dialogIds.navItem}-columns`)).toBeVisible();
  await expect(page.getByTestId(`${dialogIds.navItem}-automations`)).toHaveCount(0);
  await expect(page.getByTestId(ids.columnsPane)).toBeAttached();
  await expect(page.getByTestId(ids.automationsPane)).toHaveCount(0);
});

test('AutomationsPane_WhenStoriesBoard_ShouldHaveTheTab', async ({ mount, page }) => {
  await stubBoard(page, board('stories'));
  await mountDialog(mount, 'stories');
  await expect(page.getByTestId(`${dialogIds.navItem}-automations`)).toBeVisible();
  await expect(page.getByTestId(ids.automationsEmpty)).toBeVisible();
});

test('AutomationsPane_WhenAddedThenDeleted_ShouldListAndRemoveTheRow', async ({ mount, page }) => {
  await stubBoard(page, board('stories'));
  await mountDialog(mount, 'stories');

  await toggleFrom(page, 'New');
  await page.getByTestId(ids.transitionAddTo).selectOption({ label: 'Idea' });
  await page.getByTestId(ids.transitionAdd).click();
  await expect(page.getByTestId(ids.transitionRow)).toHaveCount(1);
  await expect(page.getByTestId(ids.transitionLabel)).toHaveText('Story · New → Idea');
  await expect(page.getByTestId(ids.transitionSummary)).toHaveText('Send to agent: no prompt yet');
  await expect(page.getByTestId(ids.transitionInvalid)).toHaveCount(0);

  await page.getByTestId(ids.transitionDelete).click();
  await expect(page.getByTestId(ids.transitionRow)).toHaveCount(0);
  await expect(page.getByTestId(ids.automationsEmpty)).toBeVisible();
});

test('AutomationsPane_WhenBugChosen_ShouldOfferTheBugStatesAndAnyState', async ({
  mount,
  page,
}) => {
  await stubBoard(page, board('stories'));
  await mountDialog(mount, 'stories');

  await page.getByTestId(ids.transitionAddType).selectOption({ label: 'Bug' });
  await fromButton(page).click();
  await expect(page.getByTestId(ids.transitionFromAny)).toHaveText('Any state');
  await expect(page.getByTestId(ids.transitionFromOption)).toHaveText(['New', 'Active']);
  await page.keyboard.press('Escape');
  await page.getByTestId(ids.transitionAddTo).selectOption({ label: 'Active' });
  await page.getByTestId(ids.transitionAdd).click();
  await expect(page.getByTestId(ids.transitionLabel)).toHaveText('Bug · Any state → Active');
});

test('AutomationsPane_WhenFeaturesBoard_ShouldHaveNoTypePicker', async ({ mount, page }) => {
  await stubBoard(page, board('features'));
  await mountDialog(mount, 'features');
  await expect(page.getByTestId(ids.transitionAddType)).toHaveCount(0);
  await page.getByTestId(ids.transitionAddTo).selectOption({ label: 'Idea' });
  await page.getByTestId(ids.transitionAdd).click();
  await expect(page.getByTestId(ids.transitionLabel)).toHaveText('Feature · Any state → Idea');
});

test('AutomationsPane_WhenDuplicate_ShouldRefuseItInline', async ({ mount, page }) => {
  await stubBoard(page, board('stories', [transition('t1', story.new, story.idea)]));
  await mountDialog(mount, 'stories');

  await toggleFrom(page, 'New');
  await page.getByTestId(ids.transitionAddTo).selectOption({ label: 'Idea' });
  await page.getByTestId(ids.transitionAdd).click();
  await expect(page.getByTestId(ids.transitionAddRefusal)).toHaveText(
    'New → Idea is already in another transition.',
  );
  await expect(page.getByTestId(ids.transitionRow)).toHaveCount(1);

  // the same states from Any state is a different transition, and the To state can't be a From
  await fromButton(page).click();
  await expect(box(page, 'Idea')).toBeDisabled();
  await anyBox(page).click();
  await page.keyboard.press('Escape');
  await page.getByTestId(ids.transitionAdd).click();
  await expect(page.getByTestId(ids.transitionRow)).toHaveCount(2);
});

test('AutomationsPane_WhenStateWasRemoved_ShouldMarkTheRowInvalidWithTheReason', async ({
  mount,
  page,
}) => {
  await stubBoard(
    page,
    board('stories', [
      transition('t1', story.new, story.idea),
      transition('t2', null, { id: 's-deleted', name: 'Review' }),
      transition('t3', { id: 's-gone', name: 'Gone' }, story.active),
      transition('t4', story.dropped, story.active),
    ]),
  );
  await mountDialog(mount, 'stories');

  const rows = page.getByTestId(ids.transitionRow);
  await expect(rows.nth(0).getByTestId(ids.transitionInvalid)).toHaveCount(0);
  await expect(rows.nth(1).getByTestId(ids.transitionInvalid)).toHaveText('Invalid');
  await expect(rows.nth(1).getByTestId(ids.transitionInvalidReason)).toContainText(
    'Review was removed',
  );
  await expect(rows.nth(2).getByTestId(ids.transitionInvalidReason)).toContainText(
    'Gone was removed',
  );
  // a Removed-category state the server still lists is live, so the transition naming it is valid
  await expect(rows.nth(3).getByTestId(ids.transitionInvalid)).toHaveCount(0);
});

test('AutomationsPane_WhenSaved_ShouldPutTheTransitionsAndKeepTheRest', async ({ mount, page }) => {
  const puts = await stubBoard(page, board('stories', [transition('t1', story.new, story.idea)]));
  await mountDialog(mount, 'stories');

  await page.getByTestId(ids.transitionAddTo).selectOption({ label: 'Active' });
  await page.getByTestId(ids.transitionAdd).click();
  await page.getByTestId(dialogIds.save).click();

  await expect.poll(() => puts.length).toBe(1);
  const sent = puts[0].settings.transitions;
  expect(sent).toHaveLength(2);
  expect(sent[0]).toEqual(severalFroms('t1', [story.new], story.idea));
  expect(sent[1]).toMatchObject({
    type: 'story',
    from: null,
    froms: [],
    to: { stateId: 's-active', name: 'Active' },
  });
  expect(sent[1].actions).toEqual([
    { id: expect.any(String), kind: 'agent', prompt: '', connectionId: null },
  ]);
  expect(puts[0].basedOn.transitions).toHaveLength(1);
});

test('AutomationsPane_WhenReadOnly_ShouldDisableEveryControl', async ({ mount, page }) => {
  const dto = board('stories', [transition('t1', story.new, story.idea, 'Review it\nmore')]);
  await stubProject(page);
  await mount(
    <AutomationsPane
      draft={dto.settings}
      onChange={() => undefined}
      readOnly
      context={{
        projectId: PROJECT_ID,
        boardId: BOARD_ID,
        level: 'stories',
        states: dto.states,
        warnings: [],
      }}
    />,
  );
  await expect(page.getByTestId(ids.transitionSummary)).toHaveText('Send to agent: Review it');
  await expect(page.getByTestId(ids.transitionDelete)).toBeDisabled();
  await expect(page.getByTestId(ids.transitionAdd)).toBeDisabled();
  await expect(page.getByTestId(ids.transitionAddFrom)).toBeDisabled();
  await expect(page.getByTestId(ids.transitionChangeFrom)).toBeDisabled();
  await expect(page.getByTestId(ids.transitionAddTo)).toBeDisabled();
  await expect(page.getByTestId(ids.transitionAddType)).toBeDisabled();
  await expect(page.getByTestId(ids.actionPrompt)).toHaveAttribute('readonly', '');
  await expect(page.getByTestId(ids.actionConnection)).toBeDisabled();
  await expect(page.getByTestId(ids.actionAdd)).toHaveCount(0);
  await expect(page.getByTestId(ids.actionRemove)).toBeDisabled();
});

const withTwoActions = (): TransitionJson => ({
  ...transition('t1', story.new, story.idea, 'first'),
  actions: [
    { id: 'a1', kind: 'agent', prompt: 'first', connectionId: null },
    { id: 'a2', kind: 'agent', prompt: 'second', connectionId: null },
  ],
});

test('AutomationsPane_WhenPromptEdited_ShouldPreviewTheServersRenderAndSave', async ({
  mount,
  page,
}) => {
  const puts = await stubBoard(page, board('stories', [transition('t1', story.new, story.idea)]));
  await page.route('**/api/markdown/render', (route) => {
    const { markdown } = route.request().postDataJSON() as { markdown: string };
    return route.fulfill({ json: { markdown, html: `<p>rendered:${markdown}</p>` } });
  });
  await mountDialog(mount, 'stories');

  await expect(page.getByTestId(ids.actionPreview)).toContainText('Nothing yet');
  await page.getByTestId(ids.actionPrompt).fill('Review **it**');
  await expect(page.getByTestId(ids.actionPreview)).toContainText('rendered:Review **it**');
  await expect(page.getByTestId(ids.transitionSummary)).toHaveText('Send to agent: Review **it**');
  await page.getByTestId(dialogIds.save).click();
  await expect.poll(() => puts.length).toBe(1);
  expect(puts[0].settings.transitions[0].actions[0].prompt).toBe('Review **it**');
});

test('AutomationsPane_WhenConnectionPickedAndCleared_ShouldSaveIdThenNull', async ({
  mount,
  page,
}) => {
  const puts = await stubBoard(page, board('stories', [transition('t1', story.new, story.idea)]));
  await mountDialog(mount, 'stories');

  const select = page.getByTestId(ids.actionConnection);
  await expect(select.locator('option')).toHaveText([
    'Project default (Home agent)',
    'Home agent',
    'Cloud agent',
  ]);
  await select.selectOption({ label: 'Cloud agent' });
  await page.getByTestId(dialogIds.save).click();
  await expect.poll(() => puts.length).toBe(1);
  expect(puts[0].settings.transitions[0].actions[0].connectionId).toBe(CONN_B);

  await select.selectOption({ label: 'Project default (Home agent)' });
  await page.getByTestId(dialogIds.save).click();
  await expect.poll(() => puts.length).toBe(2);
  expect(puts[1].settings.transitions[0].actions[0].connectionId).toBeNull();
});

test('AutomationsPane_WhenActionRemoved_ShouldKeepTheLastOne', async ({ mount, page }) => {
  await stubBoard(page, board('stories', [withTwoActions()]));
  await mountDialog(mount, 'stories');

  await expect(page.getByTestId(ids.actionRow)).toHaveCount(2);
  await expect(page.getByTestId(ids.actionLastHint)).toHaveCount(0);
  await page.getByTestId(ids.actionRemove).first().click();
  await expect(page.getByTestId(ids.actionRow)).toHaveCount(1);
  await expect(page.getByTestId(ids.actionPrompt)).toHaveValue('second');
  await expect(page.getByTestId(ids.actionRemove)).toBeDisabled();
  await expect(page.getByTestId(ids.actionLastHint)).toBeVisible();

  // Send to agent is the only action kind and one runs per transition, so no second one is offered
  await expect(page.getByTestId(ids.actionAdd)).toHaveCount(0);
});

test('AutomationsPane_WhenTransitionHasNoAction_ShouldOfferAddSendToAgent', async ({
  mount,
  page,
}) => {
  await stubBoard(
    page,
    board('stories', [{ ...transition('t1', story.new, story.idea), actions: [] }]),
  );
  await mountDialog(mount, 'stories');
  await expect(page.getByTestId(ids.actionAdd)).toBeVisible();
  await page.getByTestId(ids.actionAdd).click();
  await expect(page.getByTestId(ids.actionRow)).toHaveCount(1);
  await expect(page.getByTestId(ids.actionAdd)).toHaveCount(0);
});

const withConnection = (): TransitionJson => {
  const t = transition('t1', story.new, story.idea);
  return { ...t, actions: [{ ...t.actions[0], connectionId: CONN_B }] };
};

test('AutomationsPane_WhenConnectionsAreLoading_ShouldDisableTheSelectAndShowLoading', async ({
  mount,
  page,
}) => {
  await stubBoard(page, board('stories', [withConnection()]));
  await page.route(`**/api/projects/${PROJECT_ID}/settings`, () => new Promise(() => undefined));
  await mountDialog(mount, 'stories');

  const select = page.getByTestId(ids.actionConnection);
  await expect(select).toBeDisabled();
  await expect(select.locator('option:checked')).toHaveText('Loading…');
});

test('AutomationsPane_WhenConnectionsFailToLoad_ShouldKeepTheSavedConnectionAndSaveIt', async ({
  mount,
  page,
}) => {
  const puts = await stubBoard(page, board('stories', [withConnection()]));
  await page.route(`**/api/projects/${PROJECT_ID}/settings`, (route) =>
    route.fulfill({ status: 500, json: { error: 'boom' } }),
  );
  await mountDialog(mount, 'stories');

  const select = page.getByTestId(ids.actionConnection);
  await expect(select.locator('option:checked')).toHaveText("Couldn't load connections");
  await expect(select).toBeDisabled();
  await page.getByTestId(ids.actionPrompt).fill('edited');
  await page.getByTestId(dialogIds.save).click();
  await expect.poll(() => puts.length).toBe(1);
  expect(puts[0].settings.transitions[0].actions[0].connectionId).toBe(CONN_B);
});

test('AutomationsPane_WhenPromptOver20000Characters_ShouldShowTheLimitMessage', async ({
  mount,
  page,
}) => {
  await stubBoard(page, board('stories', [transition('t1', story.new, story.idea)]));
  await mountDialog(mount, 'stories');

  await page.getByTestId(ids.actionPrompt).fill('x'.repeat(20_000));
  await expect(page.getByTestId(ids.actionPromptError)).toHaveCount(0);
  await page.getByTestId(ids.actionPrompt).fill('x'.repeat(20_001));
  await expect(page.getByTestId(ids.actionPromptError)).toHaveText(
    'A prompt is at most 20,000 characters. This one is 20,001.',
  );
  await expect(page.getByTestId(ids.actionPrompt)).toHaveAttribute('aria-invalid', 'true');
});

test('AutomationsPane_WhenActionItemChosen_ShouldAddATransitionForIt', async ({ mount, page }) => {
  await stubBoard(page, board('stories'));
  await mountDialog(mount, 'stories');

  await expect(page.getByTestId(ids.transitionAddType).locator('option')).toHaveText([
    'Story',
    'Bug',
    'Action item',
  ]);
  await page.getByTestId(ids.transitionAddType).selectOption({ label: 'Action item' });
  await page.getByTestId(ids.transitionAddTo).selectOption({ label: 'Active' });
  await page.getByTestId(ids.transitionAdd).click();
  await expect(page.getByTestId(ids.transitionLabel)).toHaveText(
    'Action item · Any state → Active',
  );
});

test('AutomationsPane_WhenSeveralFromsAreChosen_ShouldSendThemAllAndTheFirstAsFrom', async ({
  mount,
  page,
}) => {
  const puts = await stubBoard(page, board('stories'));
  await mountDialog(mount, 'stories');

  // ticked out of order: they are sent in the order of the states
  await toggleFrom(page, 'Idea', 'New');
  await expect(fromButton(page)).toHaveAccessibleName('From: New, Idea');
  await page.getByTestId(ids.transitionAddTo).selectOption({ label: 'Active' });
  await page.getByTestId(ids.transitionAdd).click();
  await expect(page.getByTestId(ids.transitionLabel)).toHaveText('Story · New, Idea → Active');

  const [sent] = await save(page, puts);
  expect(sent.froms).toEqual([toRef(story.new), toRef(story.idea)]);
  expect(sent.from).toEqual(toRef(story.new));
});

test('AutomationsPane_WhenAnyStateIsChosen_ShouldClearTheOthers', async ({ mount, page }) => {
  await stubBoard(page, board('stories'));
  await mountDialog(mount, 'stories');

  await fromButton(page).click();
  await expect(anyBox(page)).toBeChecked();
  await box(page, 'New').click();
  await box(page, 'Idea').click();
  await expect(anyBox(page)).not.toBeChecked();
  await anyBox(page).click();
  await expect(box(page, 'New')).not.toBeChecked();
  await expect(box(page, 'Idea')).not.toBeChecked();
  await expect(fromButton(page)).toHaveText(/^Any state/);

  // clearing the last one goes back to Any state
  await box(page, 'New').click();
  await box(page, 'New').click();
  await expect(anyBox(page)).toBeChecked();
});

test('AutomationsPane_WhenToIsChosen_ShouldTakeItOutOfFrom', async ({ mount, page }) => {
  await stubBoard(page, board('stories'));
  await mountDialog(mount, 'stories');

  await toggleFrom(page, 'New', 'Active');
  await page.getByTestId(ids.transitionAddTo).selectOption({ label: 'Active' });
  await expect(fromButton(page)).toHaveAccessibleName('From: New');

  await fromButton(page).click();
  await expect(box(page, 'Active')).toBeDisabled();
  await expect(box(page, 'Active')).not.toBeChecked();
  await expect(option(page, 'Active')).toContainText('is the To state');
});

test('AutomationsPane_WhenFromChangesOnARow_ShouldKeepThePrompt', async ({ mount, page }) => {
  const puts = await stubBoard(
    page,
    board('stories', [severalFroms('t1', [story.new], story.active, 'Review it')]),
  );
  await mountDialog(mount, 'stories');

  await page.getByTestId(ids.transitionChangeFrom).click();
  await box(page, 'Idea').click();
  await expect(page.getByTestId(ids.transitionLabel)).toHaveText('Story · New, Idea → Active');
  await page.keyboard.press('Escape');
  await expect(page.getByTestId(ids.actionPrompt)).toHaveValue('Review it');

  const [sent] = await save(page, puts);
  expect(sent).toEqual(severalFroms('t1', [story.new, story.idea], story.active, 'Review it'));
});

const gone = { id: 's-gone', name: 'Triaged' };

test('AutomationsPane_WhenOneOfTwoFromsWasRemoved_ShouldSayItStillFiresFromTheOther', async ({
  mount,
  page,
}) => {
  const stored = severalFroms('t1', [story.new, gone], story.active);
  const puts = await stubBoard(page, board('stories', [stored]));
  await mountDialog(mount, 'stories');

  await expect(page.getByTestId(ids.transitionFromRemoved)).toHaveText(
    'Triaged was removed. It still fires from New.',
  );
  await expect(page.getByTestId(ids.transitionInvalid)).toHaveCount(0);
  await expect(page.getByTestId(ids.transitionLabel).getByText('Triaged')).toBeVisible();

  // an edit elsewhere keeps the removed state
  await page.getByTestId(ids.actionPrompt).fill('edited');
  const [sent] = await save(page, puts);
  expect(sent.froms).toEqual(stored.froms);

  // changing From lets it go
  await page.getByTestId(ids.transitionChangeFrom).click();
  await box(page, 'Idea').click();
  await expect(page.getByTestId(ids.transitionFromRemoved)).toHaveCount(0);
  await expect(page.getByTestId(ids.transitionLabel)).toHaveText('Story · New, Idea → Active');
});

test('AutomationsPane_WhenAFromIsInAnotherTransition_ShouldRefuseAndNameIt', async ({
  mount,
  page,
}) => {
  await stubBoard(
    page,
    board('stories', [
      severalFroms('t1', [story.new, story.idea], story.active),
      severalFroms('t2', [story.dropped], story.active),
      severalFroms('t3', [], story.active),
    ]),
  );
  await mountDialog(mount, 'stories');

  await toggleFrom(page, 'Idea', 'Dropped');
  await page.getByTestId(ids.transitionAddTo).selectOption({ label: 'Active' });
  await page.getByTestId(ids.transitionAdd).click();
  await expect(page.getByTestId(ids.transitionAddRefusal)).toHaveText(
    'Idea → Active is already in another transition.',
  );
  await expect(page.getByTestId(ids.transitionRow)).toHaveCount(3);

  const second = page.getByTestId(ids.transitionRow).nth(1);
  await second.getByTestId(ids.transitionChangeFrom).click();
  await box(page, 'New').click();
  await expect(second.getByRole('alert')).toHaveText(
    'New → Active is already in another transition.',
  );
  await expect(box(page, 'New')).not.toBeChecked();
  // Any state clashes only with Any state
  await anyBox(page).click();
  await expect(second.getByRole('alert')).toHaveText(
    'Any state → Active is already in another transition.',
  );
  await expect(second.getByTestId(ids.transitionLabel)).toHaveText('Story · Dropped → Active');
});

test('AutomationsPane_WhenAnOldDocumentHasNoFroms_ShouldShowItsFrom', async ({ mount, page }) => {
  await stubBoard(page, board('stories', [transition('t1', story.new, story.idea)]));
  await mountDialog(mount, 'stories');

  await expect(page.getByTestId(ids.transitionLabel)).toHaveText('Story · New → Idea');
  await page.getByTestId(ids.transitionChangeFrom).click();
  await expect(box(page, 'New')).toBeChecked();
  await expect(anyBox(page)).not.toBeChecked();
});

test('FromStatesPicker_WhenUsedByKeyboard_ShouldToggleAndGiveTheFocusBack', async ({
  mount,
  page,
}) => {
  await stubBoard(page, board('stories'));
  let closed = 0;
  await mountDialog(mount, 'stories', 'automations', () => closed++);

  await fromButton(page).focus();
  await page.keyboard.press('Enter');
  await expect(anyBox(page)).toBeFocused();
  await page.keyboard.press('ArrowDown');
  await expect(box(page, 'New')).toBeFocused();
  await page.keyboard.press('Space');
  await expect(box(page, 'New')).toBeChecked();
  await page.keyboard.press('ArrowDown');
  await page.keyboard.press('Space');
  await page.keyboard.press('ArrowUp');
  await page.keyboard.press('Space');
  await expect(box(page, 'New')).not.toBeChecked();
  await expect(box(page, 'Idea')).toBeChecked();
  await page.keyboard.press('Escape');
  await expect(page.getByTestId(ids.transitionFromAny)).toHaveCount(0);
  await expect(fromButton(page)).toBeFocused();
  // that Esc closed the list only; the next one reaches the settings dialog
  expect(closed).toBe(0);
  await page.keyboard.press('Escape');
  await expect.poll(() => closed).toBe(1);
});

const manyStates = storyStates(Array.from({ length: 13 }, (_, index) => `State ${index}`));

test('FromStatesPicker_WhenATickIsRefusedInALongList_ShouldShowWhyInView', async ({
  mount,
  page,
}) => {
  await page.setViewportSize({ width: 1280, height: 720 });
  await stubBoard(
    page,
    boardWithStoryStates(manyStates, [
      severalFroms('t1', [manyStates[0]], manyStates[12]),
      severalFroms('t2', [manyStates[1]], manyStates[12]),
    ]),
  );
  await mountDialog(mount, 'stories');

  await page.getByTestId(ids.transitionChangeFrom).nth(1).click();
  await option(page, 'State 0').click();
  await expect(box(page, 'State 0')).not.toBeChecked();
  await expect(page.getByRole('alert')).toHaveText(
    'State 0 → State 12 is already in another transition.',
  );
  await expect(page.getByRole('alert')).toBeInViewport({ ratio: 1 });
});

for (const [name, edit] of [
  ['FromStatesPicker_WhenEscIsPressedOnItsButton_ShouldCloseOnlyTheList', false],
  ['FromStatesPicker_WhenEscIsPressedOnItsButtonWithUnsavedEdits_ShouldCloseOnlyTheList', true],
] as const) {
  test(name, async ({ mount, page }) => {
    await stubBoard(page, board('stories', [transition('t1', story.new, story.idea)]));
    let closed = 0;
    await mountDialog(mount, 'stories', 'automations', () => closed++);
    if (edit) await page.getByTestId(ids.actionPrompt).fill('edited');

    for (const trigger of [ids.transitionAddFrom, ids.transitionChangeFrom]) {
      await page.getByTestId(trigger).click();
      await expect(anyBox(page)).toBeFocused();
      await page.keyboard.press('Shift+Tab');
      await expect(page.getByTestId(trigger)).toBeFocused();
      await page.keyboard.press('Escape');
      await expect(page.getByTestId(ids.transitionFromAny)).toHaveCount(0);
      await expect(page.getByTestId(trigger)).toBeFocused();
      await expect(page.getByTestId(dialogIds.closeGuardDiscard)).toHaveCount(0);
      expect(closed).toBe(0);
    }

    // the next Esc reaches the settings dialog
    await page.keyboard.press('Escape');
    if (edit) await expect(page.getByTestId(dialogIds.closeGuardDiscard)).toBeVisible();
    else await expect.poll(() => closed).toBe(1);
  });
}

test('FromStatesPicker_WhenFocusTabsPastTheButton_ShouldCloseTheList', async ({ mount, page }) => {
  await stubBoard(page, board('stories'));
  await mountDialog(mount, 'stories');

  await fromButton(page).click();
  await page.keyboard.press('Shift+Tab');
  await page.keyboard.press('Shift+Tab');
  await expect(page.getByTestId(ids.transitionFromAny)).toHaveCount(0);
});

const waiting = 'Waiting for customer feedback';

test('FromStatesPicker_WhenTheToStateHasALongName_ShouldKeepTheRowsHeight', async ({
  mount,
  page,
}) => {
  const states = storyStates(['New', waiting]);
  await stubBoard(page, boardWithStoryStates(states, []));
  await mountDialog(mount, 'stories');

  await page.getByTestId(ids.transitionAddTo).selectOption(states[1].id);
  await fromButton(page).click();
  const row = option(page, waiting);
  const plain = await option(page, 'New').boundingBox();
  expect((await row.boundingBox())?.height).toBe(plain?.height);
  // one line, inside the row
  expect((await row.getByText('is the To state').boundingBox())?.height).toBeLessThan(20);
});

const endless = 'Waiting for the customer to confirm the delivery address and the invoice number';

test('FromStatesPicker_WhenAStateNameIsVeryLong_ShouldCutItAndNotScrollSideways', async ({
  mount,
  page,
}) => {
  const states = storyStates([endless, 'Active']);
  await stubBoard(page, boardWithStoryStates(states, [severalFroms('t1', [states[0]], states[1])]));
  await mountDialog(mount, 'stories');

  await page.getByTestId(ids.transitionChangeFrom).click();
  const name = option(page, endless).getByTitle(endless);
  await expect(name).toHaveText(endless);
  expect(await name.evaluate((e) => e.scrollWidth > e.clientWidth)).toBe(true);
  const sideways = await page
    .getByRole('dialog', { name: 'From', exact: true })
    .evaluate((menu) =>
      [menu, ...menu.querySelectorAll('*')]
        .filter((e) => getComputedStyle(e).overflowY === 'auto')
        .map((e) => e.scrollWidth - e.clientWidth),
    );
  expect(sideways).toEqual([0]);
});
