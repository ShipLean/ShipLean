import { expect, test } from '@playwright/experimental-ct-react';
import { estimateTestIds } from '../../../components/estimate/testIds';
import { stubRetros } from '../ct/retroFixtures';
import { retrosTestIds as ids } from '../testIds';
import { tokenActions, tokenLongTitles } from './ct/tokenActions';
import { ActionsImpactHarness } from './touch/ct/ActionsImpactHarness';

// Retrospectives › Insights, Action items on a phone, in a project that estimates in tokens (SHIP-3063).

const open = { hooksConfig: { route: '/p/SHIP/retros/insights?view=actions' } };

test('TokenActionsPhone_WhenProjectInTokens_ShouldShowOwnSumAndNoneOnTheCards', async ({
  mount,
  page,
}) => {
  await stubRetros(page);
  await mount(<ActionsImpactHarness view="actions" insights={tokenActions} />, open);
  const cards = page.getByTestId(ids.retroActionCard);
  await expect(cards).toHaveCount(3);
  await expect(cards.getByTestId(estimateTestIds.mark)).toHaveText(['600k', 'Σ590k+1?', '?']);
  await expect(cards.filter({ hasText: 'pts' })).toHaveCount(0);
});

for (const theme of ['light', 'dark'] as const) {
  for (const width of [390, 320]) {
    test(`TokenActionsPhone_WhenTitlesAreLong_ShouldNotCutAnEstimate_${theme}_${width}`, async ({
      mount,
      page,
    }) => {
      await page.setViewportSize({ width, height: 800 });
      await page.evaluate((value) => (document.documentElement.dataset.theme = value), theme);
      await stubRetros(page);
      await mount(<ActionsImpactHarness view="actions" insights={tokenLongTitles} />, open);
      const marks = page.getByTestId(estimateTestIds.mark);
      await expect(marks).toHaveCount(3);
      for (const mark of await marks.all()) {
        await mark.scrollIntoViewIfNeeded();
        await expect(mark).toBeInViewport({ ratio: 1 });
      }
      expect(await page.evaluate(() => document.documentElement.scrollWidth)).toBe(width);
    });
  }
}

test('TokenActionsPhone_WhenStateIsLongBesideAWideSum_ShouldNotScrollSideways', async ({
  mount,
  page,
}) => {
  await page.setViewportSize({ width: 320, height: 800 });
  await stubRetros(page);
  const row = tokenLongTitles.actionItems[0];
  const wide = {
    ...row,
    action: { ...row.action, state: { ...row.action.state, name: 'Waiting for acceptance' } },
    tokens: {
      ...row.tokens!,
      own: 123_000_000,
      childSum: 456_000_000,
      left: 123_000_000,
      unestimated: 0,
    },
  };
  const insights = { ...tokenLongTitles, actionItems: [wide] };
  await mount(<ActionsImpactHarness view="actions" insights={insights} />, open);
  await expect(page.getByTestId(estimateTestIds.mark)).toContainText('Σ456m');
  const card = (await page.getByTestId(ids.retroActionCard).boundingBox())!;
  const mark = (await page.getByTestId(estimateTestIds.mark).boundingBox())!;
  // Inside the card's 12 px of padding.
  expect(mark.x + mark.width).toBeLessThanOrEqual(card.x + card.width - 12);
  expect(await page.evaluate(() => document.documentElement.scrollWidth)).toBe(320);
});
