import { expect, test } from '@playwright/experimental-ct-react';
import type { BoardViewDto } from '@shiplean/core/api/views';
import { Link } from 'react-router-dom';
import { BoardHarness } from '../ct/BoardHarness';
import { LocationProbe } from '../ct/LocationProbe';
import { featuresBoard, storiesBoard } from '../ct/fixtures';
import { stubBoard } from '../ct/stubApi';
import { boardTestIds as ids } from '../testIds';

const PATH = '/p/SHIP/boards/stories';
const at = (search: string) => ({ hooksConfig: { route: `${PATH}${search}` } });

// Every card the filter would hide: the columns still count them, and each is hidden.
const allHidden = (view: BoardViewDto): BoardViewDto => ({
  ...view,
  columns: view.columns.map((column) => ({ ...column, hiddenCount: column.count })),
});

// The board as the server answers it: nothing matches a keyword of `zzz`.
const answer = (view: BoardViewDto) => (search: URLSearchParams) =>
  search.get('q') === 'zzz' ? allHidden(view) : view;

test('Board_WhenOpenedWithAFilterInTheAddress_ShouldAskTheServerForIt', async ({ mount, page }) => {
  const server = await stubBoard(page, storiesBoard());
  await mount(
    <>
      <BoardHarness />
      <LocationProbe />
    </>,
    at('?q=login&assignee=u1&tag=Mobile&tag=R%26D%2Fa%2Bb+c&health=blocked&owner=u2'),
  );
  await expect(page.getByTestId(ids.columnHeader)).toHaveCount(4);
  // Health and owner are not Stories controls, so they are not asked for.
  expect(server.reads[0]).toBe('?q=login&assignee=u1&tag=Mobile&tag=R%26D%2Fa%2Bb+c');
  // D15: the bar stays closed; the button says a filter is on.
  await expect(page.getByTestId(ids.filterBar)).toHaveCount(0);
  await expect(page.getByTestId(ids.filterToggle)).toHaveText('Filter (3)');
});

test('Board_WhenFilterChanges_ShouldPutItInTheAddress', async ({ mount, page }) => {
  const server = await stubBoard(page, storiesBoard());
  await mount(
    <>
      <BoardHarness />
      <LocationProbe />
    </>,
    at('?settings=columns&item=SHIP-1'),
  );
  await page.getByTestId(ids.filterToggle).click();
  await page.getByTestId(ids.filterKeyword).fill('payout');
  await expect(page.getByTestId(ids.locationProbe)).toHaveText(
    `${PATH}?settings=columns&item=SHIP-1&q=payout`,
  );
  await expect.poll(() => server.reads.at(-1)).toBe('?q=payout');
  await page.getByTestId(ids.filterClear).click();
  await expect(page.getByTestId(ids.locationProbe)).toHaveText(
    `${PATH}?settings=columns&item=SHIP-1`,
  );
});

test('Board_WhenAllIsChosenWithOneTag_ShouldKeepItInTheAddress', async ({ mount, page }) => {
  // The Tags menu is not drawn yet, so the choice arrives the way a link brings it: match=all with one tag.
  const server = await stubBoard(page, storiesBoard());
  await mount(
    <>
      <BoardHarness />
      <LocationProbe />
    </>,
    at('?tag=Mobile&match=all'),
  );
  await expect(page.getByTestId(ids.columnHeader)).toHaveCount(4);
  // The server is not asked for match=all with one tag (C3), but the address keeps it through another change.
  expect(server.reads[0]).toBe('?tag=Mobile');
  await page.getByTestId(ids.filterToggle).click();
  await page.getByTestId(ids.filterKeyword).fill('x');
  await expect(page.getByTestId(ids.locationProbe)).toHaveText(`${PATH}?q=x&tag=Mobile&match=all`);
});

test('Board_WhenTheAddressLosesItsFilter_ShouldEmptyTheKeywordBox', async ({ mount, page }) => {
  await page.clock.install();
  const server = await stubBoard(page, storiesBoard());
  await mount(
    <>
      <BoardHarness />
      <LocationProbe />
      <Link data-testid="go-bare" to={PATH}>
        bare
      </Link>
    </>,
    at('?q=login'),
  );
  await page.getByTestId(ids.filterToggle).click();
  await expect(page.getByTestId(ids.filterKeyword)).toHaveValue('login');

  // The address sends nothing the keyword box typed before it, and it is empty afterwards.
  await page.getByTestId('go-bare').click();
  await expect(page.getByTestId(ids.filterKeyword)).toHaveValue('');
  const reads = server.reads.length;
  await page.clock.fastForward(2000);
  await expect(page.getByTestId(ids.locationProbe)).toHaveText(PATH);
  expect(server.reads.slice(reads).filter((read) => read.includes('q='))).toEqual([]);
  expect(server.reads.at(-1)).toBe('');
});

test('Board_WhenTheAddressLosesItsFilterWhileTypingIsPending_ShouldNotSendTheOldText', async ({
  mount,
  page,
}) => {
  await page.clock.install();
  const server = await stubBoard(page, storiesBoard());
  await mount(
    <>
      <BoardHarness />
      <LocationProbe />
      <Link data-testid="go-bare" to={PATH}>
        bare
      </Link>
    </>,
    at('?q=old'),
  );
  await page.getByTestId(ids.filterToggle).click();
  // Typed on top of the keyword in the address, not yet sent: the pause has not run out when the address changes.
  await page.getByTestId(ids.filterKeyword).press('End');
  await page.getByTestId(ids.filterKeyword).pressSequentially(' words');
  const reads = server.reads.length;
  await page.getByTestId('go-bare').click();
  await page.clock.fastForward(2000);
  await expect(page.getByTestId(ids.filterKeyword)).toHaveValue('');
  await expect(page.getByTestId(ids.locationProbe)).toHaveText(PATH);
  expect(server.reads.slice(reads).filter((read) => read.includes('q='))).toEqual([]);
  expect(server.reads.at(-1)).toBe('');
});

test('Board_WhenTheAddressChangesAnotherPartWhileTyping_ShouldKeepWhatIsTyped', async ({
  mount,
  page,
}) => {
  await page.clock.install();
  await stubBoard(page, storiesBoard());
  await mount(
    <>
      <BoardHarness />
      <LocationProbe />
      <Link data-testid="go-tag" to={`${PATH}?q=abc&tag=Mobile`}>
        tag
      </Link>
    </>,
    at('?q=abc'),
  );
  await page.getByTestId(ids.filterToggle).click();
  await expect(page.getByTestId(ids.filterKeyword)).toHaveValue('abc');
  await page.getByTestId(ids.filterKeyword).press('End');
  await page.getByTestId(ids.filterKeyword).pressSequentially('d');
  // The address gains a tag; the keyword in it is the one the box had sent, so the box keeps its newer text.
  await page.getByTestId('go-tag').click();
  await expect(page.getByTestId(ids.filterKeyword)).toHaveValue('abcd');
  await page.clock.fastForward(2000);
  await expect(page.getByTestId(ids.locationProbe)).toHaveText(`${PATH}?q=abcd&tag=Mobile`);
});

test('Board_WhenTheAddressDropsAKeywordTheBoxSent_ShouldNotBringItBack', async ({
  mount,
  page,
}) => {
  await page.clock.install();
  const server = await stubBoard(page, storiesBoard());
  await mount(
    <>
      <BoardHarness />
      <LocationProbe />
      <Link data-testid="go-bare" to={PATH}>
        bare
      </Link>
    </>,
    at(''),
  );
  await page.getByTestId(ids.filterToggle).click();
  await page.getByTestId(ids.filterKeyword).pressSequentially('abc');
  await page.clock.fastForward(1000);
  await expect(page.getByTestId(ids.locationProbe)).toHaveText(`${PATH}?q=abc`);
  await page.getByTestId('go-bare').click();
  await page.clock.fastForward(2000);
  await expect(page.getByTestId(ids.filterKeyword)).toHaveValue('');
  await expect(page.getByTestId(ids.locationProbe)).toHaveText(PATH);
  expect(server.reads.at(-1)).toBe('');
});

for (const [level, board, words] of [
  ['stories', storiesBoard(), 'No card matches this filter.'],
  ['features', featuresBoard(), 'No Feature matches this filter.'],
  ['epics', featuresBoard(), 'No Epic matches this filter.'],
] as const) {
  test(`Board_WhenNothingMatches_ShouldSaySoAndClear_${level}`, async ({ mount, page }) => {
    await stubBoard(page, answer(board), { level });
    await mount(
      <>
        <BoardHarness level={level} />
        <LocationProbe />
      </>,
      at('?q=zzz'),
    );
    await expect(page.getByTestId(ids.columnHeader).first()).toBeVisible();
    await expect(page.getByTestId(ids.noMatch)).toContainText(words);
    await page.getByTestId(ids.noMatchClear).click();
    await expect(page.getByTestId(ids.noMatch)).toHaveCount(0);
    await expect(page.getByTestId(ids.locationProbe)).toHaveText(PATH);
  });
}

test('Board_WhenNoFilterIsOnAndTheBoardIsEmpty_ShouldNotSayNothingMatches', async ({
  mount,
  page,
}) => {
  await stubBoard(page, allHidden(storiesBoard()));
  await mount(<BoardHarness />, at(''));
  await expect(page.getByTestId(ids.columnHeader).first()).toBeVisible();
  await expect(page.getByTestId(ids.noMatch)).toHaveCount(0);
});

test.describe('on a phone', () => {
  test.use({ viewport: { width: 390, height: 844 }, hasTouch: true });

  test('Board_WhenNothingMatches_ShouldSaySoAndClear_phone', async ({ mount, page }) => {
    await stubBoard(page, answer(storiesBoard()));
    await mount(
      <>
        <BoardHarness />
        <LocationProbe />
      </>,
      at('?q=zzz'),
    );
    await expect(page.getByTestId(ids.noMatch)).toContainText('No card matches this filter.');
    await page.getByTestId(ids.noMatchClear).tap();
    await expect(page.getByTestId(ids.noMatch)).toHaveCount(0);
    await expect(page.getByTestId(ids.locationProbe)).toHaveText(PATH);
  });
});

test('Board_WhenFilteredReadFails_ShouldOfferToClear', async ({ mount, page }) => {
  const server = await stubBoard(page, storiesBoard());
  // The server refuses an id someone edited into the link; the same board answers once the filter is gone.
  await page.route('**/api/boards/b-stories?*', (route) =>
    route.fulfill({
      status: 400,
      contentType: 'application/json',
      body: JSON.stringify({ error: 'No such sprint.', code: 'validation' }),
    }),
  );
  await mount(
    <>
      <BoardHarness />
      <LocationProbe />
    </>,
    at('?sprint=gone'),
  );
  await expect(page.getByTestId(ids.loadFailed)).toBeVisible();
  await page.getByTestId(ids.loadFailedClear).click();
  await expect(page.getByTestId(ids.locationProbe)).toHaveText(PATH);
  await expect(page.getByTestId(ids.columnHeader)).toHaveCount(4);
  expect(server.reads.at(-1)).toBe('');
});

test('Board_WhenTheBoardFailsWithNoFilter_ShouldNotOfferToClear', async ({ mount, page }) => {
  await stubBoard(page, storiesBoard());
  await page.route('**/api/boards/b-stories', (route) => route.fulfill({ status: 500 }));
  await mount(<BoardHarness />, at(''));
  await expect(page.getByTestId(ids.loadFailed)).toBeVisible();
  await expect(page.getByTestId(ids.loadFailedClear)).toHaveCount(0);
});
