import { expect, test } from '@playwright/experimental-ct-react';
import type { StateLockPhase } from '@shiplean/core/api/workItems';
import { lockedToast, stateLockChipText } from '../../../components/stateLock/stateLockText';
import { componentTestIds as sharedIds } from '../../../components/testIds';
import { BoardHarness } from '../ct/BoardHarness';
import { LocationProbe } from '../ct/LocationProbe';
import { featuresBoard, stateLock, storiesBoard, withLocks } from '../ct/fixtures';
import { stubBoard } from '../ct/stubApi';
import { boardTestIds as ids } from '../testIds';

// Cards whose state a board automation holds: what they show, and what a move of one does.

// The board's real width: the window less the 248px side menu.
test.use({ viewport: { width: 1032, height: 800 } });

type Page = Parameters<Parameters<typeof test>[2]>[0]['page'];
type Locator = ReturnType<Page['getByTestId']>;

const route = { hooksConfig: { route: '/p/SHIP/boards/stories' } };
const LONG_NAME = 'Release notes and changelog agent';

// The cells of the default lane, in track order: New, Ready (Doing), Ready (Done), In progress, Done.
const NEW = 0;
const READY = 1;
const READY_DONE = 2;
const IN_PROGRESS = 3;

const cardKeyed = (page: Page, key: string) =>
  page
    .getByTestId(ids.card)
    .filter({ has: page.getByTestId(ids.cardKey).filter({ hasText: key }) });
const cellsOf = (page: Page, laneName = 'Default lane') =>
  page
    .getByTestId(ids.lane)
    .filter({ has: page.getByTestId(ids.laneName).filter({ hasText: laneName }) })
    .getByTestId(ids.cell);
const keysIn = (page: Page, track: number) => cellsOf(page).nth(track).getByTestId(ids.cardKey);
const toasts = (page: Page) => page.getByTestId(sharedIds.toastHost).getByTestId(sharedIds.toast);
const chipOf = (card: Locator) => card.getByTestId(sharedIds.stateLockChip);

async function dragOver(page: Page, source: Locator, target: Locator) {
  const from = (await source.boundingBox())!;
  const to = (await target.boundingBox())!;
  const x = from.x + from.width / 2;
  const y = from.y + from.height / 2;
  await page.mouse.move(x, y);
  await page.mouse.down();
  await page.mouse.move(x + 6, y + 6, { steps: 4 });
  await page.mouse.move(to.x + to.width / 2, to.y + to.height / 2, { steps: 12 });
}

async function drag(page: Page, source: Locator, target: Locator) {
  await dragOver(page, source, target);
  await page.mouse.up();
}

const PHASES: StateLockPhase[] = ['starting', 'working', 'waiting', 'finishing'];

for (const phase of PHASES) {
  test(`Card_WhenLocked_ShouldShowWhoIsWorking (${phase})`, async ({ mount, page }) => {
    const lock = stateLock({ phase });
    await stubBoard(page, withLocks(storiesBoard(), { 'SHIP-160': lock }));
    await mount(<BoardHarness />, route);
    const card = cardKeyed(page, 'SHIP-160');

    await expect(chipOf(card)).toHaveText(stateLockChipText(lock));
    await expect(card.getByTestId(sharedIds.stateLockIcon)).toBeVisible();
    await expect(card).toHaveAccessibleName(`Biometric sign-in, New, ${stateLockChipText(lock)}`);
    // The pulse is the card's ::after; a card whose agent waits for a person has none.
    await expect
      .poll(() => card.evaluate((node) => getComputedStyle(node, '::after').animationName))
      .toBe(phase === 'waiting' ? 'none' : 'state-lock-pulse');
  });
}

test('Card_WhenUnlocked_ShouldLookAsBefore', async ({ mount, page }) => {
  await stubBoard(page, storiesBoard());
  await mount(<BoardHarness />, route);
  const card = cardKeyed(page, 'SHIP-160');

  await expect(card).toHaveAccessibleName('Biometric sign-in, New');
  await expect(card).not.toHaveClass(/state-lock/);
  await expect(page.getByTestId(sharedIds.stateLockChip)).toHaveCount(0);
  await expect(page.getByTestId(sharedIds.stateLockIcon)).toHaveCount(0);
});

test('Card_WhenTheAgentNameIsLong_ShouldOnlyGrowByTheChipLine', async ({ mount, page }) => {
  const server = await stubBoard(page, storiesBoard());
  await mount(<BoardHarness />, route);
  const card = cardKeyed(page, 'SHIP-160');
  await expect(card).toBeVisible();
  const before = (await card.boundingBox())!;

  server.setBoard(withLocks(storiesBoard(), { 'SHIP-160': stateLock({ agentName: LONG_NAME }) }));
  await page.getByTestId('harness-refetch').click();

  await expect(chipOf(card)).toBeVisible();
  const after = (await card.boundingBox())!;
  const chip = (await chipOf(card).boundingBox())!;
  expect(after.width).toBe(before.width);
  expect(chip.x + chip.width).toBeLessThanOrEqual(after.x + after.width);
  // The chip's 18px and the card's 4px gap, as the mock-up's chip line.
  expect(chip.height).toBe(18);
  expect(after.height - before.height).toBe(22);
});

test('Board_WhenALockedCardIsDroppedInAnotherColumn_ShouldPutItBackSendNothingAndSayWhy', async ({
  mount,
  page,
}) => {
  const lock = stateLock();
  const server = await stubBoard(page, withLocks(storiesBoard(), { 'SHIP-160': lock }));
  await mount(<BoardHarness />, route);
  const target = cellsOf(page).nth(IN_PROGRESS);

  await dragOver(page, cardKeyed(page, 'SHIP-160'), target);
  await expect(page.getByTestId(ids.dropLine)).toHaveCount(0);
  await expect(target).toHaveAttribute('data-over', 'false');
  await page.mouse.up();

  await expect(toasts(page)).toContainText(lockedToast('SHIP-160', 'New', lock));
  await expect(toasts(page).getByTestId(sharedIds.toastAction)).toHaveText('Open the session');
  await expect(keysIn(page, NEW)).toHaveText(['SHIP-160']);
  await expect(keysIn(page, IN_PROGRESS)).toHaveCount(0);
  expect(server.moves).toHaveLength(0);
});

test('Board_WhenALockedCardIsDroppedOnACardElsewhere_ShouldShowNoLineAndSayWhy', async ({
  mount,
  page,
}) => {
  const server = await stubBoard(page, withLocks(storiesBoard(), { 'SHIP-160': stateLock() }));
  await mount(<BoardHarness />, route);

  await dragOver(page, cardKeyed(page, 'SHIP-160'), cardKeyed(page, 'SHIP-161'));
  await expect(page.getByTestId(ids.dropLine)).toHaveCount(0);
  await page.mouse.up();

  await expect(toasts(page)).toContainText('SHIP-160 stays in New');
  expect(server.moves).toHaveLength(0);
});

test('Board_WhenALockedCardIsReorderedInItsColumn_ShouldSendTheMove', async ({ mount, page }) => {
  // The move is held: the stub's board never changes, so a refetch would undo what is shown.
  const server = await stubBoard(page, withLocks(storiesBoard(), { 'SHIP-161': stateLock() }), {
    holdMoves: true,
  });
  await mount(<BoardHarness />, route);

  // The Done half of its own split column.
  await drag(page, cardKeyed(page, 'SHIP-161'), cardKeyed(page, 'SHIP-162'));

  await expect.poll(() => server.moves.length).toBe(1);
  expect(server.moves[0]).toMatchObject({
    itemId: 'id-SHIP-161',
    columnId: 'col-ready',
    done: true,
    beforeItemId: 'id-SHIP-162',
  });
  await expect(keysIn(page, READY_DONE)).toHaveText(['SHIP-161', 'SHIP-162']);
  await expect(keysIn(page, READY)).toHaveCount(0);
});

test('Board_WhenTheServerAnswersStateLocked_ShouldPutItBackAndShowTheMessage', async ({
  mount,
  page,
}) => {
  const message = 'Claude has been working on SHIP-160 since 14:02. Stop it to move the item.';
  const server = await stubBoard(page, storiesBoard(), {
    answerMove: () => ({ status: 409, body: { code: 'state_locked', error: message } }),
  });
  await mount(<BoardHarness />, route);
  await expect(cardKeyed(page, 'SHIP-160')).toBeVisible();
  server.setBoard(withLocks(storiesBoard(), { 'SHIP-160': stateLock() }));

  await drag(page, cardKeyed(page, 'SHIP-160'), cellsOf(page).nth(IN_PROGRESS));

  await expect(toasts(page)).toHaveText(new RegExp(`^${message}Open the session`));
  await expect(keysIn(page, NEW)).toHaveText(['SHIP-160']);
  // The board was read again, and now knows of the lock.
  await expect(chipOf(cardKeyed(page, 'SHIP-160'))).toBeVisible();
});

test('Board_WhenTheToastActionIsPressed_ShouldOpenTheItem', async ({ mount, page }) => {
  await stubBoard(page, withLocks(storiesBoard(), { 'SHIP-160': stateLock() }));
  await mount(
    <>
      <BoardHarness />
      <LocationProbe />
    </>,
    route,
  );
  await cardKeyed(page, 'SHIP-160').focus();
  await page.keyboard.press('Alt+ArrowRight');

  await toasts(page).getByTestId(sharedIds.toastAction).click();
  await expect(page.getByTestId(ids.locationProbe)).toHaveText(
    '/p/SHIP/boards/stories?item=SHIP-160',
  );
});

test('Board_WhenALockedCardMovesByKeyboard_ShouldStayAndSayWhy', async ({ mount, page }) => {
  const lock = stateLock();
  const server = await stubBoard(page, withLocks(storiesBoard(), { 'SHIP-160': lock }));
  await mount(<BoardHarness />, route);
  const card = cardKeyed(page, 'SHIP-160');
  await card.focus();

  await page.keyboard.press('Alt+ArrowRight');

  await expect(toasts(page)).toContainText(lockedToast('SHIP-160', 'New', lock));
  await expect(keysIn(page, NEW)).toHaveText(['SHIP-160']);
  await expect(card).toBeFocused();
  expect(server.moves).toHaveLength(0);
});

test('Board_WhenALockedCardsKeyIsHeld_ShouldSayWhyOnce', async ({ mount, page }) => {
  const server = await stubBoard(page, withLocks(storiesBoard(), { 'SHIP-160': stateLock() }));
  await mount(<BoardHarness />, route);
  const card = cardKeyed(page, 'SHIP-160');
  await card.focus();
  // What becomes of each repeat of the held key, seen after the card's handler has run: none is left to the browser.
  await page.evaluate(() => {
    window.addEventListener('keydown', (event) => {
      const seen = document.body.dataset.repeats ?? '';
      document.body.dataset.repeats = `${seen}${event.repeat}:${event.defaultPrevented} `;
    });
  });

  await page.keyboard.down('Alt');
  for (let press = 0; press < 5; press += 1) await page.keyboard.down('ArrowRight');
  await page.keyboard.up('ArrowRight');
  await page.keyboard.up('Alt');

  await expect
    .poll(() => page.evaluate(() => document.body.dataset.repeats))
    .toMatch(/(true:true ){4}$/);
  await expect(toasts(page)).toHaveCount(1);
  expect(server.moves).toHaveLength(0);
});

test('Board_WhenTheLockHasNoSessionYet_ShouldOfferNoneInTheToast', async ({ mount, page }) => {
  const lock = stateLock({ phase: 'starting', sessionId: null });
  await stubBoard(page, withLocks(storiesBoard(), { 'SHIP-160': lock }));
  await mount(<BoardHarness />, route);
  await cardKeyed(page, 'SHIP-160').focus();

  await page.keyboard.press('Alt+ArrowRight');

  await expect(toasts(page)).toContainText(lockedToast('SHIP-160', 'New', lock));
  await expect(toasts(page).getByTestId(sharedIds.toastAction)).toHaveCount(0);
});

test('Card_WhenLocked_ShouldTurnMoveToDoneOff', async ({ mount, page }) => {
  await stubBoard(page, withLocks(featuresBoard(), { 'SHIP-104': stateLock() }), {
    level: 'features',
  });
  await mount(<BoardHarness level="features" />, {
    hooksConfig: { route: '/p/SHIP/boards/features' },
  });

  await expect(cardKeyed(page, 'SHIP-104').getByTestId(ids.cardMoveToDone)).toBeDisabled();
});
