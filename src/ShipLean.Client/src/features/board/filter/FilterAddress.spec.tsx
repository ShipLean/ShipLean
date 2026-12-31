import { expect, test, type ComponentFixtures } from '@playwright/experimental-ct-react';
import type { BoardViewDto } from '@shiplean/core/api/views';
import { Link, Route, Routes } from 'react-router-dom';
import { BoardHarness } from '../ct/BoardHarness';
import { BoardFilterHistoryHarness } from './ct/BoardFilterHistoryHarness';
import { filterHistoryIds as hids } from './ct/filterHistoryIds';
import { LocationProbe } from '../ct/LocationProbe';
import { TOM, column, featuresBoard, storiesBoard } from '../ct/fixtures';
import { stubBoard } from '../ct/stubApi';
import { boardTestIds as ids } from '../testIds';
import { stubSprintsOff } from '../../shell/shellFixtures';

type Page = Parameters<Parameters<typeof test>[2]>[0]['page'];
type Mount = ComponentFixtures['mount'];

// Stops the page's clock where it is, so a typing pause ends only when the spec fast-forwards it. Animation frames
// stop with it, so a click after this one is forced (Playwright waits for a frame before it clicks otherwise).
const pauseClock = (page: Page) => page.clock.pauseAt(new Date(Date.now() + 60_000));

const PATH = '/p/SHIP/boards/stories';
const MEI = { ...TOM, id: 'u-mei', name: 'Mei Tanaka', initials: 'MT' };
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
  await pauseClock(page);
  // Typed on top of the keyword in the address, not yet sent: the pause has not run out when the address changes.
  await page.getByTestId(ids.filterKeyword).press('End');
  await page.getByTestId(ids.filterKeyword).pressSequentially(' words');
  const reads = server.reads.length;
  await page.getByTestId('go-bare').click({ force: true });
  await expect(page.getByTestId(ids.locationProbe)).toHaveText(PATH);
  await page.clock.fastForward(2000);
  await expect(page.getByTestId(ids.filterKeyword)).toHaveValue('');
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
  await pauseClock(page);
  await expect(page.getByTestId(ids.filterKeyword)).toHaveValue('abc');
  await page.getByTestId(ids.filterKeyword).press('End');
  await page.getByTestId(ids.filterKeyword).pressSequentially('d');
  // The address gains a tag; the keyword in it is the one the box had sent, so the box keeps its newer text.
  await page.getByTestId('go-tag').click({ force: true });
  await expect(page.getByTestId(ids.locationProbe)).toHaveText(`${PATH}?q=abc&tag=Mobile`);
  await expect(page.getByTestId(ids.filterKeyword)).toHaveValue('abcd');
  await page.clock.fastForward(2000);
  await expect(page.getByTestId(ids.locationProbe)).toHaveText(`${PATH}?q=abcd&tag=Mobile`);
});

test('Board_WhenTwoFiltersChangeInOneTick_ShouldKeepBoth', async ({ mount, page }) => {
  const server = await stubBoard(page, storiesBoard(), { members: [TOM, MEI] });
  await mount(
    <>
      <BoardHarness />
      <LocationProbe />
    </>,
    at(''),
  );
  await page.getByTestId(ids.filterToggle).click();
  await expect(page.getByTestId(ids.filterPerson)).toHaveCount(3);
  await page.evaluate((id) => {
    for (const chip of document.querySelectorAll<HTMLElement>(`[data-testid="${id}"]`)) {
      if (chip.dataset.person !== 'none') chip.click();
    }
  }, ids.filterPerson);
  await expect(page.getByTestId(ids.locationProbe)).toHaveText(
    `${PATH}?assignee=u-tom&assignee=u-mei`,
  );
  await expect.poll(() => server.reads.at(-1)).toBe('?assignee=u-tom&assignee=u-mei');
});

test('Board_WhenAPersonIsPickedBeforeTheTypingPauseEnds_ShouldKeepBoth', async ({
  mount,
  page,
}) => {
  await page.clock.install();
  const server = await stubBoard(page, storiesBoard(), { members: [TOM, MEI] });
  await mount(
    <>
      <BoardHarness />
      <LocationProbe />
    </>,
    at(''),
  );
  await page.getByTestId(ids.filterToggle).click();
  // The people arrive after the board, and a paused clock would hold them back.
  const tom = page.getByTestId(ids.filterPerson).filter({ hasText: 'Tom Okafor' });
  await expect(tom).toBeVisible();
  await pauseClock(page);
  await page.getByTestId(ids.filterKeyword).pressSequentially('abc');
  await tom.click({ force: true });
  await expect(page.getByTestId(ids.locationProbe)).toHaveText(`${PATH}?assignee=u-tom`);
  await page.clock.fastForward(250);
  await expect(page.getByTestId(ids.locationProbe)).toHaveText(`${PATH}?q=abc&assignee=u-tom`);
  await expect.poll(() => server.reads.at(-1)).toBe('?q=abc&assignee=u-tom');
});

test('Board_WhenTypingContinuesAfterTheAddressTookTheKeyword_ShouldNotLoseTheSpace', async ({
  mount,
  page,
}) => {
  await stubBoard(page, storiesBoard());
  await mount(
    <>
      <BoardHarness />
      <LocationProbe />
    </>,
    at(''),
  );
  await page.getByTestId(ids.filterToggle).click();
  await page.getByTestId(ids.filterKeyword).pressSequentially('login ');
  await expect(page.getByTestId(ids.locationProbe)).toHaveText(`${PATH}?q=login`);
  // The address holds `login`, which is what the box sent: it must not cut the space off the box's text.
  await page.getByTestId(ids.filterKeyword).pressSequentially('page');
  await expect(page.getByTestId(ids.filterKeyword)).toHaveValue('login page');
});

test('Board_WhenFilterChanges_ShouldReplaceTheEntryAndKeepItsState', async ({ mount, page }) => {
  const server = await stubBoard(page, storiesBoard());
  await mount(<BoardFilterHistoryHarness />, { hooksConfig: { route: '/before' } });
  await page.getByTestId(hids.openItem).click();
  await expect(page.getByTestId(ids.locationProbe)).toHaveText(`${PATH}?item=SHIP-1`);

  await page.getByTestId(ids.filterToggle).click();
  await page.getByTestId(ids.filterKeyword).fill('abc');
  await expect(page.getByTestId(ids.locationProbe)).toHaveText(`${PATH}?item=SHIP-1&q=abc`);
  await page.getByTestId(ids.filterKeyword).fill('abcd');
  await expect(page.getByTestId(ids.locationProbe)).toHaveText(`${PATH}?item=SHIP-1&q=abcd`);
  // The open item's depth is still on the entry: closing the modal goes back by it.
  await expect(page.getByTestId(hids.state)).toContainText('"itemPeekDepth":1');

  // Both changes replaced the entry, so one Back leaves the board.
  await page.getByTestId(hids.back).click();
  await expect(page.getByTestId(ids.locationProbe)).toHaveText('/before');
  expect(server.reads.length).toBeGreaterThan(0);
});

test('Board_WhenComingBackFromAnotherPage_ShouldShowTheSameCards', async ({ mount, page }) => {
  const server = await stubBoard(page, storiesBoard());
  await mount(<BoardFilterHistoryHarness />, at('?tag=Mobile'));
  await page.getByTestId(ids.filterToggle).click();
  await page.getByTestId(ids.filterKeyword).fill('abc');
  await expect(page.getByTestId(ids.locationProbe)).toHaveText(`${PATH}?q=abc&tag=Mobile`);

  await page.getByTestId(hids.elsewhere).click();
  await expect(page.getByTestId(ids.locationProbe)).toHaveText('/elsewhere');
  await expect(page.getByTestId(ids.view)).toHaveCount(0);
  const reads = server.reads.length;
  await page.getByTestId(hids.back).click();

  await expect(page.getByTestId(ids.locationProbe)).toHaveText(`${PATH}?q=abc&tag=Mobile`);
  // A board mounted anew read the address.
  await expect.poll(() => server.reads.length).toBeGreaterThan(reads);
  expect(server.reads.at(-1)).toBe('?q=abc&tag=Mobile');
  await expect(page.getByTestId(ids.filterToggle)).toHaveText('Filter (2)');
});

test('Board_WhenAFilterIsOnAndOneCardIsLeft_ShouldNotSayNothingMatches', async ({
  mount,
  page,
}) => {
  const view = storiesBoard();
  const oneLeft: BoardViewDto = {
    ...view,
    columns: view.columns.map((candidate, index) =>
      column({
        ...candidate,
        hiddenCount: index === 0 ? candidate.count - 1 : candidate.count,
      }),
    ),
  };
  await stubBoard(page, (search) => (search.get('q') === 'one' ? oneLeft : view));
  await mount(<BoardHarness />, at('?q=one'));
  await expect(page.getByTestId(ids.filterToggle)).toHaveText('Filter (1)');
  await expect(page.getByTestId(ids.columnHeader).first()).toBeVisible();
  await expect(page.getByTestId(ids.noMatch)).toHaveCount(0);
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
  await expect.poll(() => server.reads.at(-1)).toBe('?q=abc');
  await page.getByTestId('go-bare').click();
  await page.clock.fastForward(2000);
  await expect(page.getByTestId(ids.filterKeyword)).toHaveValue('');
  await expect(page.getByTestId(ids.locationProbe)).toHaveText(PATH);
  await expect.poll(() => server.reads.at(-1)).toBe('');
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
    const clear = await page.getByTestId(ids.noMatchClear).boundingBox();
    expect(clear?.height ?? 0).toBeGreaterThanOrEqual(32);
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

test.describe('on a phone, a failed read', () => {
  test.use({ viewport: { width: 390, height: 844 }, hasTouch: true });

  test('Board_WhenFilteredReadFails_ShouldOfferAClearThatIsBigEnoughToTap', async ({
    mount,
    page,
  }) => {
    await stubBoard(page, storiesBoard());
    await page.route('**/api/boards/b-stories?*', (route) => route.fulfill({ status: 500 }));
    await mount(<BoardHarness />, at('?sprint=gone'));
    await expect(page.getByTestId(ids.loadFailedClear)).toBeVisible();
    const clear = await page.getByTestId(ids.loadFailedClear).boundingBox();
    expect(clear?.height ?? 0).toBeGreaterThanOrEqual(32);
  });
});

test('Board_WhenTheBoardFailsWithNoFilter_ShouldNotOfferToClear', async ({ mount, page }) => {
  await stubBoard(page, storiesBoard());
  await page.route('**/api/boards/b-stories', (route) => route.fulfill({ status: 500 }));
  await mount(<BoardHarness />, at(''));
  await expect(page.getByTestId(ids.loadFailed)).toBeVisible();
  await expect(page.getByTestId(ids.loadFailedClear)).toHaveCount(0);
});

test('Board_WhenSprintsOffAndTheAddressHasASprint_ShouldNotFilterByIt', async ({ mount, page }) => {
  const server = await stubBoard(page, storiesBoard());
  // After the board's stubs, which answer every preference: the later route wins.
  await stubSprintsOff(page);
  await mount(<BoardHarness />, at('?q=login&sprint=sprint-24'));

  await expect.poll(() => server.reads.at(-1)).toBe('?q=login');
  await expect(page.getByTestId(ids.filterToggle)).toHaveText('Filter (1)');
});

test('BoardFilter_WhenSprintsOff_ShouldOfferNoSprint', async ({ mount, page }) => {
  await stubBoard(page, storiesBoard());
  await stubSprintsOff(page);
  await mount(<BoardHarness />, at(''));

  await page.getByTestId(ids.filterToggle).click();

  await expect(page.getByTestId(ids.filterKeyword)).toBeVisible();
  await expect(page.getByTestId(ids.filterSprint)).toHaveCount(0);
});

test('StoriesBoard_WhenSprintsOffAndAddressHasASprint_ShouldShowEveryStoryAndDropItFromTheAddress', async ({
  mount,
  page,
}) => {
  const server = await stubBoard(page, storiesBoard());
  await stubSprintsOff(page);
  await mount(
    <>
      <BoardHarness />
      <LocationProbe />
    </>,
    at('?sprint=sprint-24&item=SHIP-1'),
  );

  await expect(page.getByTestId(ids.locationProbe)).not.toContainText('sprint=');
  await expect(page.getByTestId(ids.locationProbe)).toContainText('item=SHIP-1');
  await expect.poll(() => server.reads.at(-1)).toBe('');
  await expect(page.getByTestId(ids.card).first()).toBeVisible();
  await expect(page.getByTestId(ids.filterToggle)).toHaveText('Filter');
});

// The list is held on a /p/:key route, so only what this browser remembers ("off") can answer until it is let go.
async function mountRememberedOff(mount: Mount, page: Page, listed: boolean) {
  const server = await stubBoard(page, storiesBoard());
  let answer = () => {};
  const held = new Promise<void>((resolve) => (answer = resolve));
  await page.route('**/api/projects', async (route) => {
    await held;
    await route.fulfill({
      json: [{ id: 'p1', key: 'SHIP', name: 'Shipping', sprintsEnabled: listed }],
    });
  });
  await page.evaluate(() => localStorage.setItem('shiplean.sprints.SHIP', 'off'));
  await mount(
    <Routes>
      <Route
        path="/p/:key/boards/stories"
        element={
          <>
            <BoardHarness />
            <LocationProbe />
          </>
        }
      />
    </Routes>,
    at('?sprint=sprint-24'),
  );
  return { server, answer: () => answer() };
}

test('StoriesBoard_WhenRememberedOffButListSaysOn_ShouldKeepTheSprintAndFilterByIt', async ({
  mount,
  page,
}) => {
  const { server, answer } = await mountRememberedOff(mount, page, true);
  // Drawn from what is remembered: no sprint asked for, and typing doesn't take it from the address.
  await expect.poll(() => server.reads.at(-1)).toBe('');
  await page.getByTestId(ids.filterToggle).click();
  await expect(page.getByTestId(ids.filterSprint)).toHaveCount(0);
  await page.getByTestId(ids.filterKeyword).fill('login');
  await expect(page.getByTestId(ids.locationProbe)).toHaveText(`${PATH}?q=login&sprint=sprint-24`);

  answer();

  await expect(page.getByTestId(ids.filterSprint)).toBeVisible();
  await expect.poll(() => server.reads.at(-1)).toBe('?q=login&sprint=sprint-24');
  await expect(page.getByTestId(ids.locationProbe)).toHaveText(`${PATH}?q=login&sprint=sprint-24`);
});

test('StoriesBoard_WhenTheHeldListSaysOff_ShouldThenDropTheSprint', async ({ mount, page }) => {
  const { server, answer } = await mountRememberedOff(mount, page, false);
  await expect.poll(() => server.reads.at(-1)).toBe('');
  await expect(page.getByTestId(ids.locationProbe)).toHaveText(`${PATH}?sprint=sprint-24`);

  answer();

  await expect(page.getByTestId(ids.locationProbe)).toHaveText(PATH);
});
