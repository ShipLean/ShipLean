import { expect, test } from '@playwright/experimental-ct-react';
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

// The Rituals page at 390 px (design/screens/rituals-phone.light.png), in light and dark: a card per ritual, the switch at
// the right of the name, nothing scrolling sideways. The 1280 px version is RitualsList.spec.tsx.
const route = '/p/SHIP/rituals';
const [running, completed] = ritualFixtures.list.rituals;

for (const scheme of ['light', 'dark'] as const) {
  test(`RitualsList_WhenOnAPhone_ShouldShowACardPerRitualWithinTheWidth_${scheme}`, async ({
    mount,
    page,
  }) => {
    await page.emulateMedia({ colorScheme: scheme });
    await stubRituals(page, { list: listWithLongName });
    await mount(<RitualsListHarness />, { hooksConfig: { route } });

    await expect(page.getByTestId(ids.row)).toHaveCount(4);
    await expect(page.getByTestId(ids.pageSubtitle)).toBeHidden();
    const rows = page.getByTestId(ids.row);
    const first = rows.first();
    const name = (await first.getByTestId(ids.rowName).boundingBox())!;
    const schedule = (await first.getByTestId(ids.rowSchedule).boundingBox())!;
    const next = (await first.getByTestId(ids.rowNext).boundingBox())!;
    const last = (await first.getByTestId(ids.rowLastRun).boundingBox())!;
    const toggle = (await first.getByTestId(ids.ritualSwitch).boundingBox())!;
    // Name, schedule, next and last run stack; the switch sits at the right of the name.
    expect(schedule.y).toBeGreaterThanOrEqual(name.y + name.height - 1);
    expect(next.y).toBeGreaterThanOrEqual(schedule.y + schedule.height - 1);
    expect(last.y).toBeGreaterThanOrEqual(next.y + next.height - 1);
    expect(toggle.x).toBeGreaterThan(name.x + 100);
    expect(toggle.y).toBeLessThan(schedule.y + schedule.height);
    await expect(first).toContainText('Next: Today 12:00 05:00 UTC');
    const long = (await page.getByTestId(ids.rowName).last().boundingBox())!;
    await expect(page.getByTestId(ids.rowName).last()).toHaveText(LONG_RITUAL_NAME);
    expect(long.height).toBeGreaterThan(40);
    expect(long.x + long.width).toBeLessThanOrEqual(390);
    const sizes = await page.evaluate(() => ({
      scroll: document.documentElement.scrollWidth,
      client: document.documentElement.clientWidth,
    }));
    expect(sizes.scroll).toBeLessThanOrEqual(sizes.client);
  });
}

test('RitualsList_WhenOnAPhone_ShouldGiveTheNameAndTheLastRunLinkATouchTarget', async ({
  mount,
  page,
}) => {
  await stubRituals(page);
  await mount(<RitualsListHarness />, { hooksConfig: { route } });
  const first = page.getByTestId(ids.row).first();

  const name = (await first.getByTestId(ids.rowName).boundingBox())!;
  const lastRunLink = (await first.getByTestId(ids.rowLastRun).getByRole('link').boundingBox())!;

  expect(name.height).toBeGreaterThanOrEqual(32);
  expect(lastRunLink.height).toBeGreaterThanOrEqual(32);
});

test('RitualsList_WhenACardIsTappedOnAPhone_ShouldOpenTheRitual', async ({ mount, page }) => {
  await stubRituals(page);
  await mount(<RitualsListHarness />, { hooksConfig: { route } });

  await page.getByTestId(ids.row).nth(1).getByTestId(ids.rowSchedule).click();

  await expect(page.getByTestId(listHarnessIds.location)).toHaveText(
    `/p/SHIP/rituals/${completed.id}`,
  );
});

test('RitualsList_WhenTheSwitchIsTappedOnAPhone_ShouldNotOpenTheRitual', async ({
  mount,
  page,
}) => {
  const { requests } = await stubRituals(page);
  await mount(<RitualsListHarness />, { hooksConfig: { route } });
  const toggle = page.getByTestId(ids.row).first().getByTestId(ids.ritualSwitch);
  expect((await toggle.boundingBox())!.height).toBeGreaterThanOrEqual(32);

  await toggle.click();

  await expect
    .poll(() =>
      requests.some(
        (request) =>
          request.method === 'PUT' && request.url.split('?')[0].includes(`/${running.id}/`),
      ),
    )
    .toBe(true);
  await expect(page.getByTestId(listHarnessIds.location)).toHaveText(route);
});

test('RitualsList_WhenTheLastRunHasAParagraphOf2000CharactersOnAPhone_ShouldCutItAfterTwoLinesAndKeepTheTime', async ({
  mount,
  page,
}) => {
  await stubRituals(page, { list: listWithLongRunText });
  await mount(<RitualsListHarness />, { hooksConfig: { route } });
  await expect(page.getByTestId(ids.row)).toHaveCount(3);

  await expectLastRunCutAfterTwoLines(page);
  const sizes = await page.evaluate(() => ({
    scroll: document.documentElement.scrollWidth,
    client: document.documentElement.clientWidth,
  }));
  expect(sizes.scroll).toBeLessThanOrEqual(sizes.client);
});

// The mock-up's phone rules: the names are 13 px, the card and the note under it are 14 px apart.
test('RitualsList_OnAPhone_ShouldSetTheNamesInThirteenPixelsAndKeepTheNoteFourteenUnderTheCard', async ({
  mount,
  page,
}) => {
  await stubRituals(page, { list: listWithLongName });
  await mount(<RitualsListHarness />, { hooksConfig: { route } });
  await expect(page.getByTestId(ids.row)).toHaveCount(4);

  await expect(page.getByTestId(ids.rowName).first()).toHaveCSS('font-size', '13px');
  const lastRow = (await page.getByTestId(ids.row).last().boundingBox())!;
  const note = (await page.getByTestId(ids.zoneNote).boundingBox())!;
  // The card's border is 1 px below the last row.
  expect(note.y - (lastRow.y + lastRow.height + 1)).toBe(14);
});
