import { expect, test } from '@playwright/experimental-ct-react';
import type { Page } from 'playwright';
import { TOKEN_SAMPLES, withTokens } from '../../../components/estimate/ct/tokenSamples';
import { estimateTestIds } from '../../../components/estimate/testIds';
import { FEATURE_ROWS, FEATURE_TREE_ROWS, levelView } from '../ct/levelFixtures';
import { LevelSlotHarness } from '../ct/LevelSlotHarness';
import { PROJECT } from '../ct/fixtures';
import { stubLevel } from '../ct/stubLevels';
import { backlogTestIds as ids } from '../testIds';

// The Features and Epics rows on a phone, in a project that estimates in tokens.

const at = (route: string) => ({ hooksConfig: { route } });
const tokens = { ...TOKEN_SAMPLES.ownAndSum, sumOver: true };
const overflows = (page: Page) =>
  page.evaluate(() => document.documentElement.scrollWidth > document.documentElement.clientWidth);
// Every mark sits wholly inside the screen, so no number is cut off.
const marksInside = (page: Page) =>
  page
    .getByTestId(estimateTestIds.mark)
    .evaluateAll((els) =>
      els.every((e) => e.getBoundingClientRect().right <= document.documentElement.clientWidth),
    );

for (const width of [390, 320]) {
  test(`Levels_WhenTokensAt${width}_ShouldShowOwnAndSumWithoutOverflow`, async ({
    mount,
    page,
  }) => {
    await page.setViewportSize({ width, height: 800 });
    await stubLevel(
      page,
      levelView(
        'features',
        FEATURE_ROWS.map((r) => withTokens(r, tokens)),
      ),
    );
    await mount(<LevelSlotHarness project={PROJECT} />, at('/p/SHIP/backlogs/features'));

    await expect(page.getByTestId(estimateTestIds.mark)).toHaveText([
      '600kΣ750k',
      '600kΣ750k',
      '600kΣ750k',
    ]);
    expect(await overflows(page)).toBe(false);
    expect(await marksInside(page)).toBe(true);
  });

  test(`FeaturesTree_WhenTokensAt${width}_ShouldShowTheNoParentSum`, async ({ mount, page }) => {
    await page.setViewportSize({ width, height: 800 });
    const rows = FEATURE_TREE_ROWS.map((r) => withTokens(r, tokens));
    await stubLevel(page, levelView('features', rows, 'tree'));
    await mount(<LevelSlotHarness project={PROJECT} />, at('/p/SHIP/backlogs/features?mode=tree'));

    const noParent = page.locator(`[data-testid="${ids.treeGroup}"][data-kind="noParentGroup"]`);
    await expect(noParent.getByTestId(ids.treeRollup)).toHaveText('1 Feature · 600kΣ750k');
    expect(await overflows(page)).toBe(false);
    expect(await marksInside(page)).toBe(true);
  });
}
