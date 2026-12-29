import { expect, test } from '@playwright/experimental-ct-react';
import { lockedNote } from '../../../components/stateLock/stateLockText';
import { componentTestIds as sharedIds } from '../../../components/testIds';
import { touchTestIds } from '../../../touch/testIds';
import { BoardHarness } from '../ct/BoardHarness';
import { LocationProbe } from '../ct/LocationProbe';
import { stateLock, storiesBoard, withLocks } from '../ct/fixtures';
import { stubBoard } from '../ct/stubApi';
import { boardTestIds as ids } from '../testIds';

// A locked card on a phone board: what its actions sheet offers. Runs in the CT phone project.

type Page = Parameters<Parameters<typeof test>[2]>[0]['page'];
const route = { hooksConfig: { route: '/p/SHIP/boards/stories' } };

const cardKeyed = (page: Page, key: string) =>
  page
    .getByTestId(ids.card)
    .filter({ has: page.getByTestId(ids.cardKey).filter({ hasText: key }) });
const sheet = (page: Page) => page.getByTestId(touchTestIds.sheet);
const row = (page: Page, id: string) =>
  sheet(page).locator(`[data-testid="${touchTestIds.actionSheetRow}"][data-action-id="${id}"]`);

test('CardActions_WhenLockedAtTouch_ShouldTurnMovesOffAndSayWhy', async ({ mount, page }) => {
  const lock = stateLock();
  await stubBoard(page, withLocks(storiesBoard(), { 'SHIP-160': lock }));
  await mount(
    <>
      <BoardHarness />
      <LocationProbe />
    </>,
    route,
  );
  const card = cardKeyed(page, 'SHIP-160');
  await expect(card.getByTestId(sharedIds.stateLockChip)).toHaveText('Claude is working');

  await card.getByTestId(touchTestIds.moreButton).tap();

  for (const column of ['col-new:false', 'col-ready:false', 'col-ready:true', 'col-prog:false'])
    await expect(row(page, `column:${column}`)).toBeDisabled();
  // The note reads in full under the Move rows.
  const note = row(page, 'locked').getByTestId(touchTestIds.actionSheetHint);
  await expect(note).toHaveText(lockedNote(lock));
  await expect(row(page, 'locked')).toContainText('Claude is working');
  const done = (await row(page, 'column:col-done:false').boundingBox())!;
  expect((await note.boundingBox())!.y).toBeGreaterThan(done.y + done.height - 1);
  for (const id of ['open', 'assign', 'session', 'lane:lane-expedite'])
    await expect(row(page, id)).toBeEnabled();

  await row(page, 'session').tap();
  await expect(page.getByTestId(ids.locationProbe)).toHaveText(
    '/p/SHIP/boards/stories?item=SHIP-160',
  );
});

test('CardActions_WhenUnlockedAtTouch_ShouldOfferNoSessionOrNote', async ({ mount, page }) => {
  await stubBoard(page, storiesBoard());
  await mount(<BoardHarness />, route);

  await cardKeyed(page, 'SHIP-160').getByTestId(touchTestIds.moreButton).tap();

  await expect(row(page, 'column:col-prog:false')).toBeEnabled();
  await expect(row(page, 'locked')).toHaveCount(0);
  await expect(row(page, 'session')).toHaveCount(0);
});
