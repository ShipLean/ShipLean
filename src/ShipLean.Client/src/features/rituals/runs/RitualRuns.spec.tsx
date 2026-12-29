import { expect, test } from '@playwright/experimental-ct-react';
import type { Page } from 'playwright';
import type {
  RitualDto,
  RitualRunDetailDto,
  RitualRunDto,
  RitualRunsDto,
} from '@shiplean/core/api/rituals';
import { stubShell } from '../../../pages/screenshots/shellStub';
import { stubRituals, type RitualWrites } from '../ct/stubRituals';
import { LONG_RUN_TEXT, ritualFixtures } from '../fixtures';
import { ritualsTestIds as ids } from '../testIds';
import { harnessIds } from './ct/harnessIds';
import { RitualRunsHarness } from './ct/RitualRunsHarness';

// The card "Runs" of one ritual at 1280 px (design/screens/ritual.light.png): the table, the run open under its row, older runs,
// the states with no rows, and `seen`. The phone is RitualRuns.phone.spec.tsx.
const fixtures = ritualFixtures;
const ritual: RitualDto = fixtures.ritual;
const [first, second, third] = fixtures.runs.runs;
const base = '/api/projects/p1/rituals';

const olderId = '0193e000-0000-7000-8000-000000000050';
const older: RitualRunDto = {
  ...first,
  id: olderId,
  dueLabel: 'Mon 02 Nov 02:00',
  text: 'Nothing is behind.',
};
const pageTwo: RitualRunsDto = {
  runs: [
    { ...older, id: '0193e000-0000-7000-8000-000000000060', dueLabel: 'Tue 03 Nov 02:00' },
    older,
  ],
  nextBefore: null,
};
// What the server answers for one run: a completed run's closing message is the text its row shows.
const detailOf = (run: RitualRunDto): RitualRunDetailDto => ({
  ...fixtures.run,
  run,
  closingMessage: run.state === 'completed' ? run.text : fixtures.run.closingMessage,
});

const mount = async (
  page: Page,
  options: {
    ritual?: RitualDto;
    runs?: RitualRunsDto;
    writes?: RitualWrites;
    older?: boolean;
  } = {},
) => {
  await stubShell(page);
  await stubRituals(
    page,
    { runs: options.runs ?? fixtures.runs, ritual: options.ritual ?? ritual },
    options.writes,
  );
  // A one-run read answers with the run that was asked for, and 404 for one the ritual doesn't have.
  const known = [...(options.runs ?? fixtures.runs).runs, ...pageTwo.runs];
  await page.route(/\/rituals\/[^/]+\/runs\/[^/?]+$/, (route) => {
    const asked = route.request().url().split('/').pop()!;
    const run = known.find((candidate) => candidate.id === asked);
    return run === undefined
      ? route.fulfill({ status: 404, json: { error: 'Not found', code: 'not_found' } })
      : route.fulfill({ json: detailOf(run) });
  });
  // The next page, and the open run of a linked run that is older than the first page.
  await page.route(/\/rituals\/[^/]+\/runs\?before=/, (route) => route.fulfill({ json: pageTwo }));
  if (options.older === true) {
    await page.route(new RegExp(`/rituals/[^/]+/runs/${olderId}$`), (route) =>
      route.fulfill({ json: detailOf(older) }),
    );
  }
  const sent: string[] = [];
  page.on('request', (request) => {
    const url = request.url().replace(/^https?:\/\/[^/]+/, '');
    if (url.startsWith(base)) sent.push(`${request.method()} ${url}`);
  });
  return {
    sent,
    seen: () => sent.filter((line) => line.endsWith('/seen')),
    pagesAfterTheFirst: () => sent.filter((line) => line.includes('/runs?before=')),
  };
};

const reread = async (page: Page) => {
  const answered = page.waitForResponse((response) => /\/runs$/.test(response.url()));
  // dispatchEvent leaves the keyboard focus where it was.
  await page.getByTestId(harnessIds.reread).dispatchEvent('click');
  await answered;
};

test('RitualRuns_WhenOpened_ShouldListTheRunsNewestFirstWithTheCountAndWhatTheServerSaid', async ({
  mount: mountComponent,
  page,
}) => {
  await page.setViewportSize({ width: 1280, height: 900 });
  await mount(page);
  await mountComponent(<RitualRunsHarness ritual={ritual} />);

  await expect(page.getByTestId(ids.runRow)).toHaveCount(4);
  await expect(page.getByTestId(ids.runsCount)).toHaveText('43 runs since 22 Oct');
  await expect(page.getByTestId(ids.runRow).getByTestId(ids.runDue).first()).toHaveText(
    first.dueLabel,
  );
  await expect(page.getByTestId(ids.runRow).getByTestId(ids.runText).first()).toHaveText(
    first.text,
  );
  await expect(page.getByTestId(ids.runStartedBy).nth(1)).toHaveText(second.startedByLabel);
  await expect(page.getByTestId(ids.runTook).first()).toHaveText(first.tookLabel!);
  await expect(page.getByTestId(ids.runRow).getByTestId(ids.runStateChip)).toHaveCount(4);
  await expect(page.getByTestId(ids.runPanel)).toHaveCount(0);
});

test('RitualRuns_WhenARowIsClicked_ShouldOpenItAndCloseItOnTheSecondClick', async ({
  mount: mountComponent,
  page,
}) => {
  await mount(page);
  await mountComponent(<RitualRunsHarness ritual={ritual} />);

  const row = page.getByTestId(ids.runRow).first();
  await expect(row).toHaveAttribute('aria-expanded', 'false');
  await row.click();

  await expect(page.getByTestId(ids.runPanel)).toHaveAttribute('data-run-id', first.id);
  await expect(row).toHaveAttribute('aria-expanded', 'true');
  await expect(page.getByTestId(harnessIds.changes)).toHaveText(JSON.stringify([first.id]));
  // The open run sits under its own row.
  const rowBox = (await row.boundingBox())!;
  const panelBox = (await page.getByTestId(ids.runPanel).boundingBox())!;
  expect(panelBox.y).toBeGreaterThanOrEqual(rowBox.y + rowBox.height - 1);

  await row.click();

  await expect(page.getByTestId(ids.runPanel)).toHaveCount(0);
  await expect(row).toHaveAttribute('aria-expanded', 'false');
  await expect(page.getByTestId(harnessIds.changes)).toHaveText(JSON.stringify([first.id, null]));
});

test('RitualRuns_WhenOperatedWithTheKeyboard_ShouldOpenWithEnterAndCloseWithSpace', async ({
  mount: mountComponent,
  page,
}) => {
  await mount(page);
  await mountComponent(<RitualRunsHarness ritual={ritual} />);

  const due = page.getByTestId(ids.runRow).getByTestId(ids.runDue).nth(1);
  await due.focus();
  await page.keyboard.press('Enter');

  await expect(page.getByTestId(ids.runPanel)).toHaveAttribute('data-run-id', second.id);
  await expect(page.getByTestId(ids.runRow).nth(1)).toHaveAttribute('aria-expanded', 'true');
  await expect(due).toBeFocused();

  await page.keyboard.press('Space');

  await expect(page.getByTestId(ids.runPanel)).toHaveCount(0);
  await expect(page.getByTestId(harnessIds.changes)).toHaveText(JSON.stringify([second.id, null]));
});

test('RitualRuns_WhenAnotherRowIsOpened_ShouldKeepOnlyOneRunOpen', async ({
  mount: mountComponent,
  page,
}) => {
  await mount(page);
  await mountComponent(<RitualRunsHarness ritual={ritual} initialRunId={first.id} />);
  await expect(page.getByTestId(ids.runPanel)).toHaveAttribute('data-run-id', first.id);

  await page.getByTestId(ids.runRow).nth(2).click();

  await expect(page.getByTestId(ids.runPanel)).toHaveCount(1);
  await expect(page.getByTestId(ids.runPanel)).toHaveAttribute('data-run-id', third.id);
  await expect(page.getByTestId(ids.runRow).first()).toHaveAttribute('aria-expanded', 'false');
});

test('RitualRuns_WhenTheOpenPanelIsClicked_ShouldStayOpen', async ({
  mount: mountComponent,
  page,
}) => {
  await mount(page);
  await mountComponent(<RitualRunsHarness ritual={ritual} initialRunId={first.id} />);
  await expect(page.getByTestId(ids.runPanel)).toBeAttached();

  await page.getByTestId(ids.runPanel).dispatchEvent('click');

  await expect(page.getByTestId(ids.runPanel)).toHaveAttribute('data-run-id', first.id);
  await expect(page.getByTestId(harnessIds.changes)).toHaveText('[]');
});

test('RitualRuns_WhenTheLinkedRunIsOlderThanTheFirstPage_ShouldShowItAfterTheLoadedRowsAndNotTwiceOnceLoaded', async ({
  mount: mountComponent,
  page,
}) => {
  await mount(page, { older: true });
  await mountComponent(<RitualRunsHarness ritual={ritual} initialRunId={olderId} />);

  await expect(page.getByTestId(ids.runRow)).toHaveCount(5);
  await expect(page.getByTestId(ids.runRow).getByTestId(ids.runDue).last()).toHaveText(
    older.dueLabel,
  );
  await expect(page.getByTestId(ids.runRow).last()).toHaveAttribute('aria-expanded', 'true');
  await expect(page.getByTestId(ids.runPanel)).toHaveAttribute('data-run-id', olderId);

  await page.getByTestId(ids.runsMore).click();

  await expect(page.getByTestId(ids.runRow)).toHaveCount(6);
  await expect(
    page.getByTestId(ids.runRow).getByTestId(ids.runDue).filter({ hasText: older.dueLabel }),
  ).toHaveCount(1);
  await expect(page.getByTestId(ids.runPanel)).toHaveCount(1);
});

test('RitualRuns_WhenShowOlderRunsIsClicked_ShouldLoadTheNextPageOnceAndThenHideTheButton', async ({
  mount: mountComponent,
  page,
}) => {
  const sent = await mount(page);
  await mountComponent(<RitualRunsHarness ritual={ritual} />);
  await expect(page.getByTestId(ids.runRow)).toHaveCount(4);

  await page.getByTestId(ids.runsMore).click();

  await expect(page.getByTestId(ids.runRow)).toHaveCount(6);
  await expect(page.getByTestId(ids.runsMore)).toHaveCount(0);
  expect(sent.pagesAfterTheFirst()).toEqual([
    `GET ${base}/${ritual.id}/runs?before=${fixtures.runs.nextBefore}`,
  ]);
});

test('RitualRuns_WhenThereAreNoRuns_ShouldShowNoRowsAndNoButton', async ({
  mount: mountComponent,
  page,
}) => {
  await mount(page, {
    runs: { runs: [], nextBefore: null },
    ritual: { ...ritual, runCount: 0, firstRunLabel: null },
  });
  await mountComponent(
    <RitualRunsHarness ritual={{ ...ritual, runCount: 0, firstRunLabel: null }} />,
  );

  await expect(page.getByTestId(ids.runsEmpty)).toHaveText('No runs yet.');
  await expect(page.getByTestId(ids.runsCount)).toHaveCount(0);
  await expect(page.getByTestId(ids.runRow)).toHaveCount(0);
  await expect(page.getByTestId(ids.runsMore)).toHaveCount(0);
  await expect(page.getByTestId(ids.runsLoading)).toHaveCount(0);
  await expect(page.getByTestId(ids.runsError)).toHaveCount(0);
});

test('RitualRuns_WhileTheRunsLoad_ShouldShowTheLoadingLine', async ({
  mount: mountComponent,
  page,
}) => {
  await mount(page);
  let release!: () => void;
  const gate = new Promise<void>((resolve) => {
    release = resolve;
  });
  await page.route(/\/rituals\/[^/]+\/runs$/, async (route) => {
    await gate;
    await route.fulfill({ json: fixtures.runs });
  });
  await mountComponent(<RitualRunsHarness ritual={ritual} />);

  await expect(page.getByTestId(ids.runsLoading)).toBeVisible();
  await expect(page.getByTestId(ids.runRow)).toHaveCount(0);
  release();

  await expect(page.getByTestId(ids.runRow)).toHaveCount(4);
  await expect(page.getByTestId(ids.runsLoading)).toHaveCount(0);
});

test('RitualRuns_WhenTheRequestFails_ShouldShowTheErrorWithRetryAndLoadOnRetry', async ({
  mount: mountComponent,
  page,
}) => {
  await mount(page);
  let calls = 0;
  await page.route(/\/rituals\/[^/]+\/runs$/, (route) => {
    calls += 1;
    return calls === 1
      ? route.fulfill({ status: 500, json: { error: 'Server error', code: 'server_error' } })
      : route.fallback();
  });
  await mountComponent(<RitualRunsHarness ritual={ritual} />);

  await expect(page.getByTestId(ids.runsError)).toBeVisible();
  await expect(page.getByTestId(ids.runRow)).toHaveCount(0);
  await page.getByTestId(ids.runsRetry).click();

  await expect(page.getByTestId(ids.runRow)).toHaveCount(4);
  await expect(page.getByTestId(ids.runsError)).toHaveCount(0);
});

test('RitualRuns_WhenAnAdminOpensARun_ShouldSendSeenOnceEvenWhenStrictAndWhenTheRunsAreReadAgain', async ({
  mount: mountComponent,
  page,
}) => {
  const sent = await mount(page);
  await mountComponent(<RitualRunsHarness ritual={ritual} strict />);

  await page.getByTestId(ids.runRow).nth(1).click();
  await expect(page.getByTestId(ids.runPanel)).toHaveAttribute('data-run-id', second.id);
  await expect
    .poll(() => sent.seen())
    .toEqual([`POST ${base}/${ritual.id}/runs/${second.id}/seen`]);
  await reread(page);
  await reread(page);

  expect(sent.seen()).toHaveLength(1);
  await expect(page.getByTestId(ids.runPanel)).toHaveAttribute('data-run-id', second.id);
});

test('RitualRuns_WhenTheSameRunIsClosedAndOpenedAgain_ShouldNotSendSeenASecondTime', async ({
  mount: mountComponent,
  page,
}) => {
  const sent = await mount(page);
  await mountComponent(<RitualRunsHarness ritual={ritual} />);
  const row = page.getByTestId(ids.runRow).nth(1);
  await row.click();
  await expect.poll(() => sent.seen().length).toBe(1);

  await row.click();
  await expect(page.getByTestId(ids.runPanel)).toHaveCount(0);
  await row.click();
  await expect(page.getByTestId(ids.runPanel)).toHaveAttribute('data-run-id', second.id);
  await reread(page);

  expect(sent.seen()).toHaveLength(1);
});

test('RitualRuns_WhenARunIsOpenedByALink_ShouldSendSeenOnceEvenWhenStrict', async ({
  mount: mountComponent,
  page,
}) => {
  const sent = await mount(page);
  await mountComponent(<RitualRunsHarness ritual={ritual} initialRunId={third.id} strict />);

  await expect.poll(() => sent.seen()).toEqual([`POST ${base}/${ritual.id}/runs/${third.id}/seen`]);
  await reread(page);

  expect(sent.seen()).toHaveLength(1);
});

test('RitualRuns_WhenAMemberOpensRuns_ShouldNeverSendSeen', async ({
  mount: mountComponent,
  page,
}) => {
  const asMember = { ...ritual, canManage: false };
  const sent = await mount(page, { ritual: asMember });
  await mountComponent(<RitualRunsHarness ritual={asMember} initialRunId={third.id} strict />);
  await expect(page.getByTestId(ids.runPanel)).toBeAttached();
  await page.getByTestId(ids.runRow).first().click();
  await expect(page.getByTestId(ids.runPanel)).toHaveAttribute('data-run-id', first.id);

  // Every read the open run causes has been answered once the runs are read again: a seen would have gone before it.
  await reread(page);

  expect(sent.seen()).toHaveLength(0);
});

test('RitualRuns_WhenSeenFails_ShouldShowNoErrorAndNotSendItAgain', async ({
  mount: mountComponent,
  page,
}) => {
  const sent = await mount(page, {
    writes: { seen: { status: 500, json: { error: 'Server error', code: 'server_error' } } },
  });
  await mountComponent(<RitualRunsHarness ritual={ritual} initialRunId={first.id} strict />);
  await expect.poll(() => sent.seen().length).toBe(1);

  await reread(page);
  await reread(page);

  expect(sent.seen()).toHaveLength(1);
  await expect(page.getByTestId(ids.runsError)).toHaveCount(0);
  await expect(page.getByTestId(ids.runRow)).toHaveCount(4);
  await expect(page.getByTestId(ids.runPanel)).toHaveAttribute('data-run-id', first.id);
});

test('RitualRuns_WhenTheLinkedRunDoesNotExist_ShouldShowThePanelErrorWithoutLoadingPagesOrSendingSeen', async ({
  mount: mountComponent,
  page,
}) => {
  const missing = '0193e000-0000-7000-8000-0000000000ff';
  const sent = await mount(page);
  await page.route(new RegExp(`/rituals/[^/]+/runs/${missing}$`), (route) =>
    route.fulfill({ status: 404, json: { error: 'Not found', code: 'not_found' } }),
  );
  await mountComponent(<RitualRunsHarness ritual={ritual} initialRunId={missing} strict />);

  // The panel shows its error, not a run.
  await expect(page.getByTestId(ids.runError)).toHaveText("This run doesn't exist.");
  await expect(page.getByTestId(ids.runPanel)).toHaveCount(0);
  await expect(page.getByTestId(ids.runRow)).toHaveCount(4);
  await reread(page);

  expect(sent.pagesAfterTheFirst()).toHaveLength(0);
  expect(sent.seen()).toHaveLength(0);
  await expect(page.getByTestId(ids.runRow)).toHaveCount(4);
});

test('RitualRuns_WhenTheRunsAreReadAgainWhileARunIsOpen_ShouldKeepTheRowsTheOpenRunAndTheFocus', async ({
  mount: mountComponent,
  page,
}) => {
  await mount(page);
  await mountComponent(<RitualRunsHarness ritual={ritual} />);
  const due = page.getByTestId(ids.runRow).getByTestId(ids.runDue).nth(2);
  await due.focus();
  await page.keyboard.press('Enter');
  await expect(page.getByTestId(ids.runPanel)).toHaveAttribute('data-run-id', third.id);
  const before = (await page.getByTestId(ids.runRow).nth(3).boundingBox())!;

  await reread(page);

  await expect(page.getByTestId(ids.runRow)).toHaveCount(4);
  await expect(page.getByTestId(ids.runPanel)).toHaveAttribute('data-run-id', third.id);
  await expect(due).toBeFocused();
  expect(await page.getByTestId(ids.runRow).nth(3).boundingBox()).toEqual(before);
});

test('RitualRuns_WhenTheRitualHasOneRun_ShouldSayRunNotRuns', async ({
  mount: mountComponent,
  page,
}) => {
  const single = { ...ritual, runCount: 1 };
  await mount(page, { ritual: single, runs: { runs: [first], nextBefore: null } });
  await mountComponent(<RitualRunsHarness ritual={single} />);

  await expect(page.getByTestId(ids.runsCount)).toHaveText('1 run since 22 Oct');
});

// One frame after the answer, so a state change the answer caused has been drawn.
const drawn = (page: Page) =>
  page.evaluate(() => new Promise((resolve) => requestAnimationFrame(() => resolve(0))));

test('RitualRuns_WhenARefetchFailsWhileARunIsOpen_ShouldKeepTheTableAndTheSameOpenPanel', async ({
  mount: mountComponent,
  page,
}) => {
  await mount(page);
  await mountComponent(<RitualRunsHarness ritual={ritual} initialRunId={first.id} />);
  await expect(page.getByTestId(ids.runPanel)).toBeAttached();
  // React never sets this: it survives only if the panel is the same element.
  await page.getByTestId(ids.runPanel).evaluate((el) => el.setAttribute('data-kept', 'yes'));
  const due = page.getByTestId(ids.runRow).getByTestId(ids.runDue).first();
  await due.focus();
  await page.route(/\/rituals\/[^/]+\/runs$/, (route) =>
    route.fulfill({ status: 500, json: { error: 'Server error', code: 'server_error' } }),
  );

  await reread(page);
  await drawn(page);

  await expect(page.getByTestId(ids.runRow)).toHaveCount(4);
  await expect(page.getByTestId(ids.runsError)).toHaveCount(0);
  await expect(page.getByTestId(ids.runPanel)).toHaveAttribute('data-kept', 'yes');
  await expect(due).toBeFocused();
});

test('RitualRuns_WhenTheNextPageFails_ShouldSaySoBesideTheButtonAndLoadItOnTheSecondPress', async ({
  mount: mountComponent,
  page,
}) => {
  await mount(page);
  let calls = 0;
  await page.route(/\/rituals\/[^/]+\/runs\?before=/, (route) => {
    calls += 1;
    return calls === 1
      ? route.fulfill({ status: 500, json: { error: 'Server error', code: 'server_error' } })
      : route.fallback();
  });
  await mountComponent(<RitualRunsHarness ritual={ritual} initialRunId={first.id} />);
  await expect(page.getByTestId(ids.runRow)).toHaveCount(4);

  await page.getByTestId(ids.runsMore).click();

  await expect(page.getByTestId(ids.runsError)).toBeVisible();
  await expect(page.getByTestId(ids.runRow)).toHaveCount(4);
  await expect(page.getByTestId(ids.runPanel)).toHaveAttribute('data-run-id', first.id);
  await expect(page.getByTestId(ids.runsMore)).toBeEnabled();
  await page.getByTestId(ids.runsMore).click();

  await expect(page.getByTestId(ids.runRow)).toHaveCount(6);
  await expect(page.getByTestId(ids.runsError)).toHaveCount(0);
  await expect(page.getByTestId(ids.runsMore)).toHaveCount(0);
  const labels = await page.getByTestId(ids.runRow).getByTestId(ids.runDue).allTextContents();
  expect(new Set(labels).size).toBe(labels.length);
});

// A run whose state the spec changes: the list and the run answer with `live.state`.
const stubState = async (page: Page, live: { state: RitualRunDto['state'] }) => {
  const now = () => ({ ...first, state: live.state });
  await page.route(/\/rituals\/[^/]+\/runs$/, (route) =>
    route.fulfill({ json: { runs: [now(), second, third], nextBefore: null } }),
  );
  await page.route(new RegExp(`/rituals/[^/]+/runs/${first.id}$`), (route) =>
    route.fulfill({ json: detailOf(now()) }),
  );
};

test('RitualRuns_WhenALiveRunEndsWhileOpen_ShouldSendSeenOnceMoreAndNoMoreAfterThat', async ({
  mount: mountComponent,
  page,
}) => {
  const live = { state: 'working' as RitualRunDto['state'] };
  const sent = await mount(page);
  await stubState(page, live);
  await mountComponent(<RitualRunsHarness ritual={ritual} strict />);
  await page.getByTestId(ids.runRow).first().click();
  await expect.poll(() => sent.seen().length).toBe(1);

  live.state = 'completed';
  await reread(page);
  await expect.poll(() => sent.seen().length).toBe(2);
  await reread(page);
  await reread(page);
  await drawn(page);

  expect(sent.seen()).toHaveLength(2);
});

test('RitualRuns_WhenALiveRunIsReadAgainAndIsStillLive_ShouldSendSeenOnce', async ({
  mount: mountComponent,
  page,
}) => {
  const live = { state: 'needsInput' as RitualRunDto['state'] };
  const sent = await mount(page);
  await stubState(page, live);
  await mountComponent(<RitualRunsHarness ritual={ritual} initialRunId={first.id} strict />);
  await expect.poll(() => sent.seen().length).toBe(1);

  await reread(page);
  await reread(page);
  await drawn(page);

  expect(sent.seen()).toHaveLength(1);
});

test('RitualRuns_WhenALiveRunIsClosedBeforeItEnds_ShouldSendSeenAgainOnlyWhenOpenedAfterItEnded', async ({
  mount: mountComponent,
  page,
}) => {
  const live = { state: 'starting' as RitualRunDto['state'] };
  const sent = await mount(page);
  await stubState(page, live);
  await mountComponent(<RitualRunsHarness ritual={ritual} strict />);
  const row = page.getByTestId(ids.runRow).first();
  await row.click();
  await expect.poll(() => sent.seen().length).toBe(1);
  await row.click();
  await expect(page.getByTestId(ids.runPanel)).toHaveCount(0);

  live.state = 'completed';
  await reread(page);
  await drawn(page);
  expect(sent.seen()).toHaveLength(1);
  await row.click();

  await expect.poll(() => sent.seen().length).toBe(2);
  await reread(page);
  await drawn(page);
  expect(sent.seen()).toHaveLength(2);
});

test('RitualRuns_WhenALinkedRunNotLoadedYetIsLiveThenEnds_ShouldSendSeenForEachAndNotTwiceWhenTheRowAndTheReadDisagree', async ({
  mount: mountComponent,
  page,
}) => {
  const live = { state: 'working' as RitualRunDto['state'] };
  const sent = await mount(page, { older: true });
  await page.route(new RegExp(`/rituals/[^/]+/runs/${olderId}$`), (route) =>
    route.fulfill({ json: detailOf({ ...older, state: live.state }) }),
  );
  await mountComponent(<RitualRunsHarness ritual={ritual} initialRunId={olderId} strict />);
  await expect.poll(() => sent.seen().length).toBe(1);
  // The answer to `seen` reads the runs again, which would cancel a next page already on its way.
  const runsRead = `GET ${base}/${ritual.id}/runs`;
  await expect.poll(() => sent.sent.filter((line) => line === runsRead).length).toBe(2);

  // The run ends; its page then loads with the run already ended, and the read of the run says the same.
  live.state = 'completed';
  await page.route(/\/rituals\/[^/]+\/runs\?before=/, (route) =>
    route.fulfill({
      json: { ...pageTwo, runs: [{ ...older, state: 'completed' }] },
    }),
  );
  await page.getByTestId(ids.runsMore).click();
  // The rows are five before and after (the linked run moves into its page), so the button going says the page is here.
  await expect(page.getByTestId(ids.runsMore)).toHaveCount(0);
  await expect(page.getByTestId(ids.runRow)).toHaveCount(5);
  await expect.poll(() => sent.seen().length).toBe(2);
  await reread(page);
  await drawn(page);

  expect(sent.seen()).toHaveLength(2);
});

for (const scheme of ['light', 'dark'] as const) {
  test(`RitualRuns_At1280px_ShouldFitTheCardAndNothingScrollsSideways_${scheme}`, async ({
    mount: mountComponent,
    page,
  }) => {
    await page.setViewportSize({ width: 1280, height: 900 });
    await page.emulateMedia({ colorScheme: scheme });
    await mount(page);
    await mountComponent(<RitualRunsHarness ritual={ritual} initialRunId={first.id} />);
    await expect(page.getByTestId(ids.runRow)).toHaveCount(4);

    const sizes = await page.evaluate(() => ({
      scroll: document.documentElement.scrollWidth,
      client: document.documentElement.clientWidth,
    }));
    expect(sizes.scroll).toBeLessThanOrEqual(sizes.client);
    const card = (await page.getByTestId(ids.runs).boundingBox())!;
    const lastTook = (await page.getByTestId(ids.runTook).last().boundingBox())!;
    expect(lastTook.x + lastTook.width).toBeLessThanOrEqual(card.x + card.width);
    await page.screenshot({
      path: `${process.env.RITUAL_SHOTS ?? 'test-results'}/ritual-runs-${scheme}.png`,
    });
  });
}

test('RitualRuns_WhenARunTookUnderAMinuteOrNearlyADay_ShouldShowTheWholeLabelInsideTheCell', async ({
  mount: mountComponent,
  page,
}) => {
  await page.setViewportSize({ width: 1280, height: 900 });
  const labels = ['under 1 min', '23 h 59 min'];
  const runs = labels.map((tookLabel, index) => ({
    ...fixtures.runs.runs[index],
    state: 'completed' as const,
    tookLabel,
  }));
  await mount(page, { runs: { runs, nextBefore: null } });
  await mountComponent(<RitualRunsHarness ritual={ritual} />);
  await expect(page.getByTestId(ids.runRow)).toHaveCount(2);

  // The cell's box doesn't grow with its text, so measure the text itself: it must end inside the cell's content box and the card.
  const ends = await page.getByTestId(ids.runTook).evaluateAll((cells) =>
    cells.map((cell) => {
      const range = document.createRange();
      range.selectNodeContents(cell);
      const style = getComputedStyle(cell);
      const box = cell.getBoundingClientRect();
      return {
        text: cell.textContent,
        textEnd: range.getBoundingClientRect().right,
        contentEnd: box.right - parseFloat(style.paddingRight),
      };
    }),
  );
  const card = (await page.getByTestId(ids.runs).boundingBox())!;
  expect(ends.map((end) => end.text)).toEqual(labels);
  for (const end of ends) {
    expect(end.textEnd, end.text ?? '').toBeLessThanOrEqual(end.contentEnd + 0.5);
    expect(end.textEnd, end.text ?? '').toBeLessThanOrEqual(card.x + card.width);
  }
});

test('RitualRuns_WhenARunHasAParagraphOf2000Characters_ShouldCutItAfterTwoLinesAndNotScrollSideways', async ({
  mount: mountComponent,
  page,
}) => {
  await page.setViewportSize({ width: 1280, height: 900 });
  const long = { ...first, text: LONG_RUN_TEXT };
  await mount(page, { runs: { runs: [long, second], nextBefore: null } });
  await mountComponent(<RitualRunsHarness ritual={ritual} />);
  await expect(page.getByTestId(ids.runRow)).toHaveCount(2);

  // A line is the height of the one-line text in the next row. The text is the part of the cell that is cut, which is not the
  // cell: a cell is as tall as its row.
  const heights = await page.getByTestId(ids.runRow).evaluateAll(
    (rows, id) =>
      rows.slice(0, 2).map((row) => {
        const cell = row.querySelector(`[data-testid="${id}"]`)!;
        return (cell.firstElementChild ?? cell).getBoundingClientRect().height;
      }),
    ids.runText,
  );
  const lines = heights[0] / heights[1];
  expect(lines).toBeLessThanOrEqual(2.05);
  expect(lines).toBeGreaterThan(1.5);
  // The cut text is still all in the page: only what is shown is cut.
  await expect(page.getByTestId(ids.runText).first()).toHaveText(LONG_RUN_TEXT);
  const sizes = await page.evaluate(() => ({
    scroll: document.documentElement.scrollWidth,
    client: document.documentElement.clientWidth,
  }));
  expect(sizes.scroll).toBeLessThanOrEqual(sizes.client);
});

test('RitualRuns_WhenTheOpenRunHasAParagraphOf2000Characters_ShouldShowItWholeInThePanel', async ({
  mount: mountComponent,
  page,
}) => {
  await page.setViewportSize({ width: 1280, height: 900 });
  const long = { ...first, text: LONG_RUN_TEXT };
  await mount(page, { runs: { runs: [long, second], nextBefore: null } });
  await mountComponent(<RitualRunsHarness ritual={ritual} initialRunId={long.id} />);

  // The panel shows the text as the closing message, whole: nothing in it is cut, and it is taller than the row's two lines.
  const closing = page.getByTestId(ids.runPanel).getByTestId(ids.runClosing);
  await expect(closing).toContainText(LONG_RUN_TEXT);
  const shown = await closing.evaluate((element) => ({
    cut: [element, ...element.querySelectorAll('*')].some(
      (part) => part.scrollHeight > part.clientHeight,
    ),
    height: element.getBoundingClientRect().height,
  }));
  const cell = await page
    .getByTestId(ids.runRow)
    .first()
    .getByTestId(ids.runText)
    .evaluate((td) => (td.firstElementChild ?? td).getBoundingClientRect().height);
  expect(shown.cut).toBe(false);
  expect(shown.height).toBeGreaterThan(cell * 3);
});
