import { expect, test } from '@playwright/experimental-ct-react';
import { stubShell } from '../../../pages/screenshots/shellStub';
import { stubRituals } from '../ct/stubRituals';
import { ritualFixtures } from '../fixtures';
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
