import { expect, test } from '@playwright/experimental-ct-react';
import { stubShell } from '../../../pages/screenshots/shellStub';
import { stubRituals } from '../ct/stubRituals';
import { LONG_RUN_TEXT, ritualFixtures } from '../fixtures';
import { ritualsTestIds as ids } from '../testIds';
import { RitualRunsHarness } from './ct/RitualRunsHarness';

// The card "Runs" on a phone (390 px, design/screens/ritual-phone.light.png): each run is a card with its date and state on the
// first line, what happened under them, and who started it and how long it took on the last line. The count is hidden. The
// 1280 px version is RitualRuns.spec.tsx.
const ritual = ritualFixtures.ritual;
const [first] = ritualFixtures.runs.runs;

for (const scheme of ['light', 'dark'] as const) {
  test(`RitualRuns_At390px_ShouldShowEachRunAsACardAndNothingScrollsSideways_${scheme}`, async ({
    mount,
    page,
  }) => {
    await page.emulateMedia({ colorScheme: scheme });
    await stubShell(page);
    await stubRituals(page);
    await mount(<RitualRunsHarness ritual={ritual} initialRunId={first.id} />);
    await expect(page.getByTestId(ids.runRow)).toHaveCount(4);
    await expect(page.getByTestId(ids.runPanel)).toBeAttached();

    const row = (await page.getByTestId(ids.runRow).nth(1).boundingBox())!;
    const due = (await page.getByTestId(ids.runRow).getByTestId(ids.runDue).nth(1).boundingBox())!;
    const chip = (await page
      .getByTestId(ids.runRow)
      .getByTestId(ids.runStateChip)
      .nth(1)
      .boundingBox())!;
    const text = (await page
      .getByTestId(ids.runRow)
      .getByTestId(ids.runText)
      .nth(1)
      .boundingBox())!;
    const by = (await page.getByTestId(ids.runStartedBy).nth(1).boundingBox())!;
    const took = (await page.getByTestId(ids.runTook).nth(1).boundingBox())!;
    // Date and state share the first line, the text is under both, the last line holds who and how long.
    expect(chip.x).toBeGreaterThan(due.x + due.width);
    expect(chip.x + chip.width).toBeLessThanOrEqual(row.x + row.width);
    expect(Math.abs(chip.y + chip.height / 2 - (due.y + due.height / 2))).toBeLessThan(8);
    expect(text.y).toBeGreaterThanOrEqual(Math.max(due.y + due.height, chip.y + chip.height) - 1);
    expect(by.y).toBeGreaterThanOrEqual(text.y + text.height - 1);
    expect(took.x).toBeGreaterThan(by.x + by.width);
    expect(Math.abs(took.y - by.y)).toBeLessThan(8);
    expect(took.x + took.width).toBeLessThanOrEqual(row.x + row.width);
    // The open run's panel sits under its row and inside the card.
    const card = (await page.getByTestId(ids.runs).boundingBox())!;
    expect(card.x).toBeGreaterThanOrEqual(0);
    expect(card.x + card.width).toBeLessThanOrEqual(390);
    await expect(page.getByTestId(ids.runsCount)).toBeHidden();
    const sizes = await page.evaluate(() => ({
      scroll: document.documentElement.scrollWidth,
      client: document.documentElement.clientWidth,
    }));
    expect(sizes.scroll).toBeLessThanOrEqual(sizes.client);
    await page.screenshot({
      fullPage: true,
      path: `${process.env.RITUAL_SHOTS ?? 'test-results'}/ritual-runs-phone-${scheme}.png`,
    });
  });
}

test('RitualRuns_WhenARunHasAParagraphOf2000CharactersOnAPhone_ShouldCutItAfterTwoLinesAndNotScrollSideways', async ({
  mount,
  page,
}) => {
  await stubShell(page);
  await stubRituals(page, {
    runs: {
      runs: [{ ...first, text: LONG_RUN_TEXT }, ...ritualFixtures.runs.runs.slice(1)],
      nextBefore: null,
    },
  });
  await mount(<RitualRunsHarness ritual={ritual} />);
  await expect(page.getByTestId(ids.runRow)).toHaveCount(4);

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
  const sizes = await page.evaluate(() => ({
    scroll: document.documentElement.scrollWidth,
    client: document.documentElement.clientWidth,
  }));
  expect(sizes.scroll).toBeLessThanOrEqual(sizes.client);
});

// The mock-up's phone rules: the tint of the open run runs on around its card (`.open>td` keeps it), the card's header is
// 36 px, and a row's text and its last line use the 1.45 line.
test('RitualRuns_OnAPhoneWithARunOpen_ShouldTintTheCardsSurroundAndKeepTheDesignsHeaderAndLines', async ({
  mount,
  page,
}) => {
  await stubShell(page);
  await stubRituals(page);
  await mount(<RitualRunsHarness ritual={ritual} initialRunId={first.id} />);
  await expect(page.getByTestId(ids.runPanel)).toBeAttached();

  const around = await page.getByTestId(ids.runPanel).evaluate((panel) => {
    const style = getComputedStyle(panel.parentElement!);
    return { colour: style.backgroundColor, left: style.paddingLeft, bottom: style.paddingBottom };
  });
  const selected = await page
    .getByTestId(ids.runRow)
    .first()
    .evaluate((row) => getComputedStyle(row).backgroundColor);
  expect(around.colour).toBe(selected);
  expect(around.colour).not.toBe('rgba(0, 0, 0, 0)');
  expect([around.left, around.bottom]).toEqual(['10px', '10px']);
  const card = (await page.getByTestId(ids.runs).boundingBox())!;
  const firstRow = (await page.getByTestId(ids.runRow).first().boundingBox())!;
  // The card's border, its 36 px header (border included), then the first row.
  expect(firstRow.y - card.y).toBe(37);
  const text = page.getByTestId(ids.runText).first();
  await expect(text).toHaveCSS('line-height', '17.4px');
  await expect(page.getByTestId(ids.runStartedBy).first()).toHaveCSS('line-height', '15.95px');
});
