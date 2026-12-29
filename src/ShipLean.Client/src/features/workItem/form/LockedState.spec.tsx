import { expect, test } from '@playwright/experimental-ct-react';
import type { ApiError } from '@shiplean/core/api/client';
import type { StateDto } from '@shiplean/core/api/projects';
import type { WorkItemDto, WorkItemPatch } from '@shiplean/core/api/workItems';
import { stateLockBarSentence } from '../../../components/stateLock/stateLockText';
import { componentTestIds } from '../../../components/testIds';
import { agentPanelTestIds } from '../../agentPanel/testIds';
import { panelWith } from '../../agentPanel/ct/fixtures';
import { feature, stubFeature } from '../../feature/ct/stubFeature';
import { featureTestIds } from '../../feature/testIds';
import { workItemHarnessIds as harness } from '../ct/harnessIds';
import { priya, stateLock, story } from '../ct/fixtures';
import { stubApi } from '../ct/stubApi';
import { stubComments } from '../ct/stubDetails';
import { stubSide } from '../ct/stubSide';
import { WorkItemFormHarness } from '../ct/WorkItemFormHarness';
import { workItemTestIds as ids } from '../testIds';
import { STALE_MESSAGE, TITLE_REQUIRED_MESSAGE } from './WorkItemForm';

const route = { hooksConfig: { route: '/p/SHIP/items/SHIP-141' } };
const locked: WorkItemDto = { ...story, stateLock };
const undone = 'Your change of the state was undone: Claude is working on this.';
const refusal: ApiError = {
  error: 'Claude has been working on SHIP-141 since 14:02.',
  code: 'state_locked',
};

type StubbedPage = Parameters<typeof stubApi>[0] &
  Parameters<typeof stubSide>[0] &
  Parameters<typeof stubComments>[0] &
  Parameters<typeof stubFeature>[0];

const featureStates: StateDto[] = [
  { id: 's-idea', type: 'feature', name: 'Idea', category: 'proposed', order: 1, itemCount: 0 },
  {
    id: 's-active',
    type: 'feature',
    name: 'Active',
    category: 'inProgress',
    order: 2,
    itemCount: 1,
  },
];

test('ItemPage_WhenLocked_ShouldSayWhoIsWorkingAndTurnTheStateOff', async ({ mount, page }) => {
  await stubApi(page, locked);
  const screen = await mount(<WorkItemFormHarness itemKey="SHIP-141" />, route);

  const bar = screen.getByTestId(componentTestIds.stateLockBar);
  await expect(bar).toContainText(stateLockBarSentence(stateLock));
  await expect(screen.getByTestId(componentTestIds.stateLockOpenSession)).toBeVisible();
  const above = (await bar.boundingBox())!;
  const fields = (await screen.getByTestId(ids.fields).boundingBox())!;
  expect(above.y + above.height).toBeLessThanOrEqual(fields.y);
  const button = screen.getByTestId(ids.stateButton);
  await expect(button).toHaveAccessibleName('State, Claude is working');
  await expect(button.getByTestId(componentTestIds.stateLockIcon)).toBeVisible();

  await button.click();

  await expect(screen.getByTestId(componentTestIds.stateMenuLockedNote)).toHaveText(
    'Locked while Claude works. Stop the agent to move it yourself.',
  );
  const options = screen.getByTestId(componentTestIds.stateMenuOption);
  await expect(options).toHaveCount(2);
  await expect(options.filter({ hasText: 'New' })).toHaveAttribute('aria-disabled', 'true');
  await options.filter({ hasText: 'New' }).click({ force: true });
  await expect(button).toContainText('Active');
  await expect(screen.getByTestId(ids.saveState)).toHaveText('Saved · revision 7');
});

test('ItemPage_WhenLockedAndTheStripIsFull_ShouldShowTheWholeStateName', async ({
  mount,
  page,
}) => {
  await stubApi(page, locked);
  const screen = await mount(<WorkItemFormHarness itemKey="SHIP-141" />, route);
  const name = screen.getByTestId(ids.stateButton).getByTestId(componentTestIds.stateDot);
  await expect(name).toHaveText('Active');

  for (let width = 920; width <= 1440; width += 20) {
    await page.setViewportSize({ width, height: 800 });
    const hidden = await name.evaluate((dot) => {
      const box = dot.parentElement!;
      return dot.getBoundingClientRect().right - box.getBoundingClientRect().right;
    });
    expect(hidden, `cut at ${width}px`).toBeLessThanOrEqual(0.5);
  }
});

test('ItemPage_WhenLocked_ShouldLeaveTheSameRoomEachSideInTheStateButton', async ({
  mount,
  page,
}) => {
  await stubApi(page, locked);
  const screen = await mount(<WorkItemFormHarness itemKey="SHIP-141" />, route);
  const button = screen.getByTestId(ids.stateButton);
  const icon = button.getByTestId(componentTestIds.stateLockIcon);
  await expect(icon).toBeVisible();

  const box = (await button.boundingBox())!;
  const dot = (await button.getByTestId(componentTestIds.stateDot).boundingBox())!;
  const lockIcon = (await icon.boundingBox())!;
  const left = dot.x - box.x;
  const right = box.x + box.width - (lockIcon.x + lockIcon.width);
  expect(Math.abs(left - right), `${left}px left, ${right}px right`).toBeLessThanOrEqual(0.5);
  const spare = await button.evaluate(
    (b) =>
      b.closest('[data-field]')!.getBoundingClientRect().right - b.getBoundingClientRect().right,
  );
  expect(spare, 'runs into the next cell').toBeGreaterThanOrEqual(0);
});

test('ItemPage_WhenLocked_ShouldStillSaveTheTitle', async ({ mount, page }) => {
  const api = await stubApi(page, locked);
  const screen = await mount(<WorkItemFormHarness itemKey="SHIP-141" />, route);

  await screen.getByTestId(ids.title).fill('Pay with a saved card');
  await screen.getByTestId(ids.save).click();

  await expect(screen.getByTestId(ids.saveState)).toHaveText('Saved · revision 8');
  expect(api.patches[0]?.changes.title).toEqual({ value: 'Pay with a saved card' });
  expect(api.patches[0]?.changes.state).toBeNull();
  await expect(screen.getByTestId(ids.saveError)).toHaveCount(0);
});

test('ItemPage_WhenTheLockArrivesWithAnUnsavedState_ShouldUndoOnlyTheState', async ({
  mount,
  page,
}) => {
  const api = await stubApi(page, story);
  const screen = await mount(<WorkItemFormHarness itemKey="SHIP-141" />, route);
  const button = screen.getByTestId(ids.stateButton);
  await button.click();
  await screen.getByTestId(componentTestIds.stateMenuOption).filter({ hasText: 'New' }).click();
  const title = screen.getByTestId(ids.title);
  await title.fill('Pay with a saved card');
  await title.evaluate((input: HTMLInputElement) => input.setSelectionRange(3, 3));

  api.setCurrent(locked);
  // A click from script: the page reads the item again and the focus stays where it is.
  await screen.getByTestId(harness.refetch).evaluate((el: HTMLElement) => el.click());

  await expect(screen.getByTestId(componentTestIds.stateLockBar)).toBeVisible();
  await expect(button).toContainText('Active');
  await expect(screen.getByTestId(ids.stateNote)).toHaveText(undone);
  await expect(screen.getByTestId(ids.saveState)).toHaveText('Unsaved: Title');
  await expect(title).toHaveValue('Pay with a saved card');
  await expect(title).toBeFocused();
  expect(await title.evaluate((input: HTMLInputElement) => input.selectionStart)).toBe(3);

  // The lock ends: the bar and the line go, and nothing else changes.
  api.setCurrent(story);
  await screen.getByTestId(harness.refetch).evaluate((el: HTMLElement) => el.click());
  await expect(screen.getByTestId(componentTestIds.stateLockBar)).toHaveCount(0);
  await expect(screen.getByTestId(ids.stateNote)).toHaveCount(0);
  await expect(title).toBeFocused();
  await expect(title).toHaveValue('Pay with a saved card');
});

test('ItemPage_WhenTheSaveItselfStartsTheLock_ShouldSayNothingWasUndone', async ({
  mount,
  page,
}) => {
  const api: Awaited<ReturnType<typeof stubApi>> = await stubApi(page, story, () => {
    // The move was written, and the agent has already moved the item back before the page reads it again.
    api.setCurrent(locked);
    return {
      status: 200,
      body: { id: story.id, key: story.key, revision: 8, changes: [], notices: [] },
    };
  });
  const release = api.holdPatches();
  const screen = await mount(<WorkItemFormHarness itemKey="SHIP-141" />, route);
  await screen.getByTestId(ids.stateButton).click();
  await screen.getByTestId(componentTestIds.stateMenuOption).filter({ hasText: 'New' }).click();
  await screen.getByTestId(ids.save).click();
  await expect.poll(() => api.patches.length).toBe(1);

  // The lock's event is read while the save is still in flight.
  await screen.getByTestId(harness.refetch).click();
  await expect(screen.getByTestId(componentTestIds.stateLockBar)).toBeVisible();
  await expect(screen.getByTestId(ids.stateButton)).toContainText('New');
  release();

  await expect(screen.getByTestId(ids.saveState)).toHaveText('Saved · revision 8');
  await expect(screen.getByTestId(ids.stateButton)).toContainText('Active');
  await expect(screen.getByTestId(ids.stateNote)).toHaveCount(0);
});

test('ItemPage_WhenSavingAnswersStateLocked_ShouldShowTheMessageAndKeepTheDraft', async ({
  mount,
  page,
}) => {
  const patches: WorkItemPatch[] = [];
  const api = await stubApi(page, story, (patch) => {
    patches.push(patch);
    return { status: 409, body: refusal };
  });
  const screen = await mount(<WorkItemFormHarness itemKey="SHIP-141" />, route);
  const button = screen.getByTestId(ids.stateButton);
  await button.click();
  await screen.getByTestId(componentTestIds.stateMenuOption).filter({ hasText: 'New' }).click();
  await screen.getByTestId(ids.title).fill('Pay with a saved card');
  // The lock began after the page read the item.
  api.setCurrent(locked);

  await screen.getByTestId(ids.save).click();

  // The page read the item again: it shows the lock, and the state that can't be saved goes back.
  await expect(screen.getByTestId(componentTestIds.stateLockBar)).toBeVisible();
  await expect(screen.getByTestId(ids.stateNote)).toHaveText(`${refusal.error} ${undone}`);
  await expect(screen.getByTestId(ids.fields).getByRole('alert')).toContainText(refusal.error);
  await expect(screen.getByTestId(ids.title)).toHaveValue('Pay with a saved card');
  await expect(screen.getByTestId(ids.saveState)).toHaveText('Unsaved: Title');
  await expect(screen.getByTestId(ids.save)).toBeEnabled();
  expect(patches).toHaveLength(1);
});

test('ItemPage_WhenStateLockedButTheLockHasEnded_ShouldKeepTheWholeDraft', async ({
  mount,
  page,
}) => {
  await stubApi(page, story, () => ({ status: 409, body: refusal }));
  const screen = await mount(<WorkItemFormHarness itemKey="SHIP-141" />, route);
  await screen.getByTestId(ids.stateButton).click();
  await screen.getByTestId(componentTestIds.stateMenuOption).filter({ hasText: 'New' }).click();

  await screen.getByTestId(ids.save).click();

  await expect(screen.getByTestId(ids.stateNote)).toHaveText(refusal.error);
  await expect(screen.getByTestId(ids.stateButton)).toContainText('New');
  await expect(screen.getByTestId(ids.saveState)).toHaveText('Unsaved: State');

  await screen.getByTestId(ids.discard).click();
  await expect(screen.getByTestId(ids.stateNote)).toHaveCount(0);
});

test('ItemPage_WhenAnother409Arrives_ShouldStillSayStale', async ({ mount, page }) => {
  await stubApi(page, story, () => ({
    status: 409,
    body: { error: 'Something else.', code: 'conflict' },
  }));
  const screen = await mount(<WorkItemFormHarness itemKey="SHIP-141" />, route);
  await screen.getByTestId(ids.points).fill('8');

  await screen.getByTestId(ids.save).click();

  await expect(screen.getByTestId(ids.saveError)).toHaveText(STALE_MESSAGE);
  await expect(screen.getByTestId(ids.points)).toHaveValue('8');
});

test('ItemPage_WhenAStaleWriteFindsALockedItem_ShouldShowTheBarOnceItIsRead', async ({
  mount,
  page,
}) => {
  const theirs: WorkItemDto = { ...story, revision: 8, points: 13 };
  const api = await stubApi(page, story, () => ({
    status: 409,
    body: {
      error: 'Someone else saved this item first.',
      code: 'conflict',
      current: { ...theirs, stateLock: null },
      theirChanges: [],
    },
  }));
  const screen = await mount(<WorkItemFormHarness itemKey="SHIP-141" />, route);
  await screen.getByTestId(ids.title).fill('Pay with a saved card');
  await screen.getByTestId(ids.save).click();
  await expect(screen.getByTestId(ids.conflict)).toBeVisible();
  await expect(screen.getByTestId(componentTestIds.stateLockBar)).toHaveCount(0);
  api.setCurrent({ ...theirs, stateLock });

  await screen.getByTestId(ids.conflictReloadTheirs).click();

  await expect(screen.getByTestId(ids.points)).toHaveValue('13');
  await expect(screen.getByTestId(componentTestIds.stateLockBar)).toBeVisible();
});

// The by-key read, held back from the moment `hold` is called. A held read answers with the item as it was then.
async function holdableReads(page: Parameters<typeof stubApi>[0], item: WorkItemDto) {
  let held: Promise<void> | null = null;
  let release = () => {};
  const asked: string[] = [];
  let holdOnce = false;
  await page.route('**/api/projects/p1/work-items/by-key/*', async (route) => {
    const gate = held;
    if (!gate) return (route as unknown as { fallback(): Promise<void> }).fallback();
    asked.push(route.request().url());
    if (holdOnce) held = null;
    await gate;
    return route.fulfill({
      status: 200,
      contentType: 'application/json',
      body: JSON.stringify(item),
    });
  });
  return {
    asked,
    hold: (options: { once?: boolean } = {}) => {
      holdOnce = options.once ?? false;
      held = new Promise<void>((resolve) => {
        release = resolve;
      });
    },
    release: () => release(),
  };
}

test('ItemPage_WhenTheClockStepsBackBeforeASave_ShouldReadTheItemAgain', async ({
  mount,
  page,
}) => {
  await stubApi(page, locked);
  const screen = await mount(<WorkItemFormHarness itemKey="SHIP-141" />, route);
  await screen.getByTestId(ids.title).fill('Pay with a saved card');
  // The read that filled the page now looks like one from the future.
  await page.evaluate(() => {
    const now = Date.now.bind(Date);
    Date.now = () => now() - 60_000;
  });

  await screen.getByTestId(ids.save).click();

  await expect(screen.getByTestId(ids.saveState)).toHaveText('Saved · revision 8');
  await expect(screen.getByTestId(ids.saveError)).toHaveCount(0);
});

test('ItemPage_WhenAReadIsInFlightAtTheSave_ShouldNotTakeItsAnswer', async ({ mount, page }) => {
  await stubApi(page, locked);
  const reads = await holdableReads(page, locked);
  const screen = await mount(<WorkItemFormHarness itemKey="SHIP-141" />, route);
  await screen.getByTestId(ids.title).fill('Pay with a saved card');
  // A read that began before the save, as an event's refetch does. It is not answered until the end.
  reads.hold({ once: true });
  await screen.getByTestId(harness.refetch).click();
  await expect.poll(() => reads.asked.length).toBe(1);

  await screen.getByTestId(ids.save).click();

  await expect(screen.getByTestId(ids.saveState)).toHaveText('Saved · revision 8');
  reads.release();
  await expect(screen.getByTestId(ids.saveState)).toHaveText('Saved · revision 8');
  await expect(screen.getByTestId(ids.saveError)).toHaveCount(0);
});

test('ItemPage_WhenASaveFailsAfterARefusal_ShouldKeepTheTwoMessagesApart', async ({
  mount,
  page,
}) => {
  await stubApi(page, story, () => ({ status: 409, body: refusal }));
  const screen = await mount(<WorkItemFormHarness itemKey="SHIP-141" />, route);
  await screen.getByTestId(ids.stateButton).click();
  await screen.getByTestId(componentTestIds.stateMenuOption).filter({ hasText: 'New' }).click();
  await screen.getByTestId(ids.save).click();
  await expect(screen.getByTestId(ids.stateNote)).toHaveText(refusal.error);

  await screen.getByTestId(ids.title).fill('');
  await screen.getByTestId(ids.save).click();

  await expect(screen.getByTestId(ids.saveError)).toHaveText(TITLE_REQUIRED_MESSAGE);
  await expect(screen.getByTestId(ids.stateNote)).toHaveText(refusal.error);
});

for (const action of ['conflictReloadTheirs', 'conflictReapplyMine'] as const) {
  test(`ItemPage_WhenTheirsIsShownBeforeTheReadAnswers_ShouldKeepTheBar ${action}`, async ({
    mount,
    page,
  }) => {
    await stubApi(page, locked, () => ({
      status: 409,
      body: {
        error: 'Someone else saved this item first.',
        code: 'conflict',
        current: { ...story, stateLock: null, revision: 8, points: 13 },
        theirChanges: [],
      },
    }));
    const reads = await holdableReads(page, locked);
    const screen = await mount(<WorkItemFormHarness itemKey="SHIP-141" />, route);
    await screen.getByTestId(ids.title).fill('Pay with a saved card');
    await screen.getByTestId(ids.save).click();
    await expect(screen.getByTestId(ids.conflict)).toBeVisible();
    reads.hold();

    await screen.getByTestId(ids[action]).click();

    await expect(screen.getByTestId(ids.points)).toHaveValue('13');
    await expect.poll(() => reads.asked.length).toBeGreaterThan(0);
    await expect(screen.getByTestId(componentTestIds.stateLockBar)).toBeVisible();
    reads.release();
  });
}

async function stubFeaturePage(page: StubbedPage, item: WorkItemDto) {
  const api = await stubApi(page, item);
  await stubSide(page, priya, [], []);
  await stubComments(page, priya, []);
  await stubFeature(page);
  await page.route('**/api/projects/p1/states', (r) =>
    r.fulfill({
      status: 200,
      contentType: 'application/json',
      body: JSON.stringify(featureStates),
    }),
  );
  await page.route('**/api/work-items/*/agent-sessions', (r) =>
    r.fulfill({
      status: 200,
      contentType: 'application/json',
      body: JSON.stringify(panelWith([])),
    }),
  );
  return api;
}

test('FeaturePage_WhenStillTrueIsStale_ShouldKeepTheBarUntilTheReadAnswers', async ({
  mount,
  page,
}) => {
  const item: WorkItemDto = { ...feature, stateLock };
  await stubFeaturePage(page, item);
  await page.route('**/api/work-items/*/status/confirm', (r) =>
    r.fulfill({
      status: 409,
      contentType: 'application/json',
      body: JSON.stringify({
        error: 'Someone else saved this item first.',
        code: 'conflict',
        current: { ...item, stateLock: null, revision: item.revision + 1 },
        theirChanges: [],
      }),
    }),
  );
  const reads = await holdableReads(page, item);
  const screen = await mount(<WorkItemFormHarness itemKey="SHIP-100" />, {
    hooksConfig: { route: '/p/SHIP/items/SHIP-100' },
  });
  await expect(screen.getByTestId(componentTestIds.stateLockBar)).toBeVisible();
  reads.hold();

  await screen.getByTestId(featureTestIds.statusStillTrue).click();

  await expect(screen.getByTestId(featureTestIds.statusError)).toBeVisible();
  await expect.poll(() => reads.asked.length).toBeGreaterThan(0);
  await expect(screen.getByTestId(componentTestIds.stateLockBar)).toBeVisible();
  reads.release();
});

test('FeaturePage_WhenLocked_ShouldLockTheStateAndKeepStillTrue', async ({ mount, page }) => {
  const item: WorkItemDto = {
    ...feature,
    state: { id: 's-active', name: 'Active', category: 'inProgress' },
    stateLock,
  };
  const api = await stubFeaturePage(page, item);
  const confirmed: unknown[] = [];
  await page.route('**/api/work-items/*/status/confirm', (r) => {
    confirmed.push(r.request().postDataJSON());
    return r.fulfill({ json: { ...item, revision: item.revision + 1 } });
  });
  const screen = await mount(<WorkItemFormHarness itemKey="SHIP-100" />, {
    hooksConfig: { route: '/p/SHIP/items/SHIP-100' },
  });

  const bar = screen.getByTestId(componentTestIds.stateLockBar);
  const band = screen.getByTestId(featureTestIds.statusBand);
  await expect(bar).toContainText(stateLockBarSentence(stateLock));
  const above = (await bar.boundingBox())!;
  expect(above.y + above.height).toBeLessThanOrEqual((await band.boundingBox())!.y);

  const stripState = screen.getByTestId(ids.stateButton);
  await expect(stripState.getByTestId(componentTestIds.stateLockIcon)).toBeVisible();
  await stripState.click();
  await expect(screen.getByTestId(componentTestIds.stateMenuLockedNote)).toBeVisible();
  await page.keyboard.press('Escape');

  await screen.getByTestId(featureTestIds.statusEdit).click();
  const editorState = screen.getByTestId(featureTestIds.statusEditState);
  await expect(editorState).toHaveAccessibleName('State, Claude is working');
  await editorState.click();
  await expect(screen.getByTestId(componentTestIds.stateMenuLockedNote)).toBeVisible();
  await expect(
    screen.getByTestId(componentTestIds.stateMenuOption).filter({ hasText: 'Idea' }),
  ).toHaveAttribute('aria-disabled', 'true');
  await page.keyboard.press('Escape');
  await screen.getByTestId(featureTestIds.statusEditCancel).click();

  await screen.getByTestId(featureTestIds.statusStillTrue).click();
  await expect.poll(() => confirmed).toEqual([{ revision: item.revision }]);

  await screen.getByTestId(featureTestIds.statusEdit).click();
  await screen.getByTestId(featureTestIds.statusEditLine).fill('Waiting on the vault rate limit.');
  await screen.getByTestId(ids.save).click();
  await expect.poll(() => api.patches.length).toBe(1);
  expect(api.patches[0]?.changes.statusLine).toEqual({ value: 'Waiting on the vault rate limit.' });
  expect(api.patches[0]?.changes.state).toBeNull();

  const panel = screen.getByTestId(agentPanelTestIds.panel);
  await expect(panel).not.toBeInViewport();
  await screen.getByTestId(componentTestIds.stateLockOpenSession).click();
  await expect(panel).toBeInViewport();
});
