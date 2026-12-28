import { expect, test } from '@playwright/experimental-ct-react';
import type { MountResult } from '@playwright/experimental-ct-react';
import type { Page } from 'playwright';
import type { RitualListDto } from '@shiplean/core/api/rituals';
import { ritualsList } from '../../../pages/screenshots/fixtures/rituals';
import { stubRituals } from '../ct/stubRituals';
import {
  listWithLongName,
  listWithLongRunText,
  LONG_RITUAL_NAME,
  ritualFixtures,
} from '../fixtures';
import { ritualsTestIds as ids } from '../testIds';
import { expectLastRunCutAfterTwoLines } from './ct/cutAfterTwoLines';
import { listHarnessIds } from './ct/harnessIds';
import { RitualsListHarness } from './ct/RitualsListHarness';

// The Rituals page at 1280 px (design/screens/rituals.light.png, rituals-empty, rituals-blocked) in light and dark. The phone is
// RitualsList.phone.spec.tsx.
const [running, completed, off] = ritualFixtures.list.rituals;
const route = '/p/SHIP/rituals';

type Mount = (
  component: React.JSX.Element,
  options: { hooksConfig: { route: string } },
) => Promise<MountResult>;

const show = async (mount: Mount, page: Page, list: RitualListDto = ritualFixtures.list) => {
  await page.setViewportSize({ width: 1280, height: 800 });
  const stubbed = await stubRituals(page, { list });
  await mount(<RitualsListHarness />, { hooksConfig: { route } });
  return stubbed;
};

const rowOf = (page: Page, ritualId: string) =>
  page.getByTestId(ids.row).and(page.locator(`[data-ritual-id="${ritualId}"]`));

const noSidewaysScroll = async (page: Page) => {
  const sizes = await page.evaluate(() => ({
    scroll: document.documentElement.scrollWidth,
    client: document.documentElement.clientWidth,
  }));
  expect(sizes.scroll).toBeLessThanOrEqual(sizes.client);
};

for (const scheme of ['light', 'dark'] as const) {
  test(`RitualsList_WhenAdmin_ShouldShowEachRitualInTheServersOrderWithItsLabels_${scheme}`, async ({
    mount,
    page,
  }) => {
    await page.emulateMedia({ colorScheme: scheme });
    await show(mount, page);

    await expect(page.getByTestId(ids.pageTitle)).toHaveText('Rituals');
    await expect(page.getByTestId(ids.pageSubtitle)).toHaveText(
      'Prompts an agent runs on a schedule',
    );
    await expect(page.getByTestId(ids.rowName)).toHaveText(
      ritualFixtures.list.rituals.map((item) => item.name),
    );
    const first = rowOf(page, running.id);
    await expect(first.getByTestId(ids.rowSchedule)).toHaveText(running.scheduleText);
    await expect(first.getByTestId(ids.rowNext)).toHaveText('Today 12:00');
    await expect(first.getByTestId(ids.rowNextUtc)).toHaveText('05:00 UTC');
    await expect(first.getByTestId(ids.runStateChip)).toHaveAttribute('data-state', 'working');
    await expect(first.getByTestId(ids.rowLastRun)).toContainText(
      'Checking 412 links on the help pages',
    );
    await expect(first.getByTestId(ids.rowLastRun)).toContainText('Today 10:00');
    const second = rowOf(page, completed.id);
    await expect(second.getByTestId(ids.runStateChip)).toHaveAttribute('data-state', 'completed');
    await expect(second.getByTestId(ids.rowLastRun)).toContainText('Fri 02:00');
    await expect(first.getByTestId(ids.ritualSwitch)).toBeChecked();
    await expect(page.getByTestId(ids.newRitual)).toHaveText('New ritual');
    await expect(page.getByTestId(ids.zoneNote)).toHaveText(
      'Times are in your time zone, Bangkok.',
    );
    await expect(page.getByTestId(ids.blocked)).toHaveCount(0);
    await noSidewaysScroll(page);
  });
}

test('RitualsList_WhenARitualIsOff_ShouldSayOffInsteadOfANextRunAndShowTheSwitchOff', async ({
  mount,
  page,
}) => {
  await show(mount, page);

  const row = rowOf(page, off.id);
  await expect(row.getByTestId(ids.rowNext)).toHaveText('Off');
  await expect(row.getByTestId(ids.rowNextUtc)).toHaveCount(0);
  await expect(row.getByTestId(ids.ritualSwitch)).not.toBeChecked();
});

test('RitualsList_WhenARitualHasNoRuns_ShouldSayThereAreNoRunsAndOfferNoRunLink', async ({
  mount,
  page,
}) => {
  await show(mount, page);

  const row = rowOf(page, off.id);
  await expect(row.getByTestId(ids.rowLastRun)).toHaveText('No runs yet');
  await expect(row.getByTestId(ids.runStateChip)).toHaveCount(0);
});

test('RitualsList_WhenMember_ShouldShowOnAndOffWordsAndNoNewRitualButton', async ({
  mount,
  page,
}) => {
  await show(mount, page, { ...ritualFixtures.list, canManage: false });

  await expect(page.getByTestId(ids.newRitual)).toHaveCount(0);
  await expect(page.getByTestId(ids.pageTitle)).toBeVisible();
  const switches = page.getByTestId(ids.ritualSwitch);
  await expect(switches).toHaveText([
    'Run Broken link check: On',
    'Run Nightly dependency check: On',
    'Run Stale pull request sweep: Off',
  ]);
  await expect(page.getByRole('switch')).toHaveCount(0);
});

test('RitualsList_WhenAdmin_ShouldTurnARitualOffFromItsRowWithoutOpeningIt', async ({
  mount,
  page,
}) => {
  const { requests } = await show(mount, page);

  await rowOf(page, running.id).getByTestId(ids.ritualSwitch).click();

  await expect
    .poll(() =>
      requests.filter((request) => request.method === 'PUT').map((request) => request.body),
    )
    .toEqual([{ enabled: false }]);
  await expect(page.getByTestId(listHarnessIds.location)).toHaveText(route);
});

test('RitualsList_WhenTheSwitchGetsSpaceFromTheKeyboard_ShouldToggleItAndNotOpenTheRow', async ({
  mount,
  page,
}) => {
  const { requests } = await show(mount, page);
  const toggle = rowOf(page, running.id).getByTestId(ids.ritualSwitch);

  await toggle.focus();
  await page.keyboard.press('Space');
  await page.keyboard.press('Enter');

  await expect.poll(() => requests.filter((request) => request.method === 'PUT').length).toBe(1);
  await expect(page.getByTestId(listHarnessIds.location)).toHaveText(route);
});

test('RitualsList_WhenARowIsClicked_ShouldOpenTheRitual', async ({ mount, page }) => {
  await show(mount, page);

  await rowOf(page, completed.id).getByTestId(ids.rowSchedule).click();

  await expect(page.getByTestId(listHarnessIds.location)).toHaveText(
    `/p/SHIP/rituals/${completed.id}`,
  );
});

test('RitualsList_WhenTheNameGetsEnterFromTheKeyboard_ShouldOpenTheRitual', async ({
  mount,
  page,
}) => {
  await show(mount, page);

  await rowOf(page, completed.id).getByTestId(ids.rowName).focus();
  await page.keyboard.press('Enter');

  await expect(page.getByTestId(listHarnessIds.location)).toHaveText(
    `/p/SHIP/rituals/${completed.id}`,
  );
});

test('RitualsList_WhenTheLastRunStateIsClicked_ShouldOpenThatRunOnly', async ({ mount, page }) => {
  await show(mount, page);
  const lastRun = completed.lastRun!;

  await rowOf(page, completed.id).getByTestId(ids.runStateChip).click();

  await expect(page.getByTestId(listHarnessIds.location)).toHaveText(
    `/p/SHIP/rituals/${completed.id}?run=${lastRun.id}`,
  );
});

test('RitualsList_WhenNoRituals_ShouldShowTheEmptyPageWithOneNewRitualButton', async ({
  mount,
  page,
}) => {
  await show(mount, page, { ...ritualFixtures.list, rituals: [] });

  await expect(page.getByTestId(ids.empty)).toBeVisible();
  await expect(page.getByTestId(ids.newRitual)).toHaveCount(1);
  await expect(page.getByTestId(ids.row)).toHaveCount(0);
  await expect(page.getByTestId(ids.zoneNote)).toHaveCount(0);
});

test('RitualsList_WhenNoRitualsAndMember_ShouldShowTheMemberEmptyPage', async ({ mount, page }) => {
  await show(mount, page, { ...ritualFixtures.list, canManage: false, rituals: [] });

  await expect(page.getByTestId(ids.empty)).toBeVisible();
  await expect(page.getByTestId(ids.starter)).toHaveCount(0);
  await expect(page.getByTestId(ids.newRitual)).toHaveCount(0);
});

for (const scheme of ['light', 'dark'] as const) {
  test(`RitualsList_WhenTheConnectionIsMissing_ShouldShowTheNoteAboveTheStillListedRituals_${scheme}`, async ({
    mount,
    page,
  }) => {
    await page.emulateMedia({ colorScheme: scheme });
    await show(mount, page, { ...ritualFixtures.list, connectionMissing: true });

    await expect(page.getByTestId(ids.blocked)).toBeVisible();
    await expect(page.getByTestId(ids.row)).toHaveCount(3);
    await expect(page.getByTestId(ids.newRitual)).toHaveCount(1);
    const note = (await page.getByTestId(ids.blocked).boundingBox())!;
    const firstRow = (await page.getByTestId(ids.row).first().boundingBox())!;
    expect(note.y + note.height).toBeLessThan(firstRow.y);
    expect(note.x).toBe(16);
  });
}

test('RitualsList_WhenARitualNameIsVeryLong_ShouldWrapItWithinTheWidth', async ({
  mount,
  page,
}) => {
  await show(mount, page, listWithLongName);

  const name = page.getByTestId(ids.rowName).last();
  await expect(name).toHaveText(LONG_RITUAL_NAME);
  const box = (await name.boundingBox())!;
  expect(box.height).toBeGreaterThan(30);
  expect(box.x + box.width).toBeLessThanOrEqual(1280);
  await noSidewaysScroll(page);
});

test('RitualsList_WhileLoading_ShouldSayLoadingAndShowNoRows', async ({ mount, page }) => {
  await page.setViewportSize({ width: 1280, height: 800 });
  await stubRituals(page);
  await page.route('**/api/projects/p1/rituals', () => new Promise(() => undefined));
  await mount(<RitualsListHarness />, { hooksConfig: { route } });

  await expect(page.getByTestId(ids.listLoading)).toBeVisible();
  await expect(page.getByTestId(ids.row)).toHaveCount(0);
  await expect(page.getByTestId(ids.newRitual)).toHaveCount(0);
});

test('RitualsList_WhenTheFirstReadFails_ShouldShowTheErrorAndReadAgainOnRetry', async ({
  mount,
  page,
}) => {
  await page.setViewportSize({ width: 1280, height: 800 });
  await stubRituals(page);
  let reads = 0;
  await page.route('**/api/projects/p1/rituals', (request) => {
    reads += 1;
    return reads === 1
      ? request.fulfill({
          status: 500,
          json: { error: 'The rituals could not be read.', code: 'internal_error' },
        })
      : request.fulfill({ json: ritualFixtures.list });
  });
  await mount(<RitualsListHarness />, { hooksConfig: { route } });

  await expect(page.getByTestId(ids.listError)).toContainText('The rituals could not be read.');
  await expect(page.getByTestId(ids.row)).toHaveCount(0);
  await page.getByTestId(ids.listRetry).click();

  await expect(page.getByTestId(ids.row)).toHaveCount(3);
  await expect(page.getByTestId(ids.listError)).toHaveCount(0);
});

test('RitualsList_WhenARefetchFails_ShouldKeepTheLoadedListAndShowNoError', async ({
  mount,
  page,
}) => {
  await page.setViewportSize({ width: 1280, height: 800 });
  await stubRituals(page);
  let reads = 0;
  await page.route('**/api/projects/p1/rituals', (request) => {
    reads += 1;
    return reads === 1
      ? request.fulfill({ json: ritualFixtures.list })
      : request.fulfill({ status: 500, json: { error: 'down', code: 'internal_error' } });
  });
  await mount(<RitualsListHarness />, { hooksConfig: { route } });
  await expect(page.getByTestId(ids.row)).toHaveCount(3);

  await page.getByTestId(listHarnessIds.refetch).click();

  // The read ended in an error: the query says so, and the list is still there.
  await expect(page.getByTestId(listHarnessIds.status)).toHaveText('error/idle');
  await expect(page.getByTestId(ids.listError)).toHaveCount(0);
  await expect(page.getByTestId(ids.row)).toHaveCount(3);
  await expect(page.getByTestId(ids.rowName).first()).toHaveText(running.name);
});

test('RitualsList_WhenARefetchChangesARow_ShouldKeepTheFocusAndTheScrollPosition', async ({
  mount,
  page,
}) => {
  await page.setViewportSize({ width: 1280, height: 300 });
  await stubRituals(page);
  const many: RitualListDto = {
    ...ritualFixtures.list,
    rituals: Array.from({ length: 12 }, (_, index) => ({
      ...completed,
      id: `0193e000-0000-7000-8000-0000000002${String(index).padStart(2, '0')}`,
      name: `Ritual number ${index}`,
    })),
  };
  let reads = 0;
  await page.route('**/api/projects/p1/rituals', (request) => {
    reads += 1;
    const changed =
      reads === 1
        ? many
        : {
            ...many,
            rituals: many.rituals.map((item, index) =>
              index === 9
                ? {
                    ...item,
                    lastRun: { ...item.lastRun!, state: 'failed' as const },
                  }
                : item,
            ),
          };
    return request.fulfill({ json: changed });
  });
  await mount(<RitualsListHarness />, { hooksConfig: { route } });
  const name = page.getByTestId(ids.rowName).nth(9);
  await name.focus();
  await page.evaluate(() => window.scrollTo(0, document.documentElement.scrollHeight));
  const scrolled = await page.evaluate(() => window.scrollY);
  expect(scrolled).toBeGreaterThan(100);

  await page.getByTestId(listHarnessIds.refetch).click();

  await expect(page.getByTestId(ids.row).nth(9).getByTestId(ids.runStateChip)).toHaveAttribute(
    'data-state',
    'failed',
  );
  await expect(name).toBeFocused();
  expect(await page.evaluate(() => window.scrollY)).toBe(scrolled);
});

test('RitualsList_WhenTheLastRunHasAParagraphOf2000Characters_ShouldCutItAfterTwoLinesAndKeepTheTime', async ({
  mount,
  page,
}) => {
  await show(mount, page, listWithLongRunText);

  await expectLastRunCutAfterTwoLines(page);
  await noSidewaysScroll(page);
});

test('RitualsList_WhenTheLastRunIsShort_ShouldPutTheTimeOnTheTextsLine', async ({
  mount,
  page,
}) => {
  await show(mount, page);
  // The page runs over the 16px gutter on each side, which a mount leaves out, so this is its width in a 1280px window.
  await page.setViewportSize({ width: 1280 + 32, height: 800 });

  const cell = rowOf(page, running.id).getByTestId(ids.rowLastRun);
  const cut = (await cell.getByTestId(ids.rowLastRunText).boundingBox())!;
  const time = (await cell.getByTestId(ids.rowLastRunTime).boundingBox())!;
  const parts = {
    textTop: cut.y,
    textRight: cut.x + cut.width,
    timeTop: time.y,
    timeLeft: time.x,
  };
  // The same line, after the text.
  expect(Math.abs(parts.timeTop - parts.textTop)).toBeLessThan(4);
  expect(parts.timeLeft).toBeGreaterThanOrEqual(parts.textRight);
});

test('RitualsList_WhenTheLastRunIsTwoLines_ShouldShowItWholeAndNeverNarrowItForTheTime', async ({
  mount,
  page,
}) => {
  await show(mount, page, ritualsList);

  const cell = rowOf(page, completed.id).getByTestId(ids.rowLastRun);
  const row = (await cell.getByTestId(ids.rowLastRunLine).boundingBox())!;
  const box = (await cell.getByTestId(ids.rowLastRunText).boundingBox())!;
  const time = (await cell.getByTestId(ids.rowLastRunTime).boundingBox())!;
  const cutFacts = await cell.getByTestId(ids.rowLastRunText).evaluate((cut) => ({
    whole: cut.scrollHeight <= cut.clientHeight,
    text: cut.textContent,
    lines: cut.getBoundingClientRect().height / parseFloat(getComputedStyle(cut).lineHeight),
  }));
  const parts = {
    ...cutFacts,
    rowWidth: row.width,
    boxWidth: box.width,
    under: time.y >= box.y + box.height - 1,
    after: time.x >= box.x + box.width && time.y < box.y + box.height,
  };
  expect(parts.text).toBe('3 packages behind. Opened pull request #482 with the two safe updates.');
  expect(parts.whole).toBe(true);
  expect(parts.lines).toBeLessThanOrEqual(2.05);
  // The time is under the text or after it. With the time under, the text has the whole width; with it after, the text is one line.
  expect(parts.under || parts.after).toBe(true);
  if (parts.under) expect(parts.boxWidth).toBeGreaterThanOrEqual(parts.rowWidth - 1);
  else expect(parts.lines).toBeLessThan(1.5);
});
