import { expect, test } from '@playwright/experimental-ct-react';
import type { RetroInsightsDto } from '@shiplean/core/api/retros';
import { estimateTestIds } from '../../../components/estimate/testIds';
import { stubRetros } from '../ct/retroFixtures';
import { retrosTestIds as ids } from '../testIds';
import { insightsProject } from './ct/insightsProject';
import { tokenActions, tokenLongTitles } from './ct/tokenActions';
import { ActionsImpactHarness } from './touch/ct/ActionsImpactHarness';

// Retrospectives › Insights, Action items, in a project that estimates in tokens (SHIP-3063).

const open = { hooksConfig: { route: '/p/SHIP/retros/insights?view=actions' } };
type Page = Parameters<typeof stubRetros>[0];

async function stubUnit(page: Page, estimateUnit: 'points' | 'tokens') {
  await page.route(
    (url) => url.pathname === '/api/projects',
    (route) => route.fulfill({ json: [{ ...insightsProject, estimateUnit }] }),
  );
}

const view = (insights: RetroInsightsDto) => (
  <ActionsImpactHarness view="actions" insights={insights} />
);

test('TokenActions_WhenProjectInTokens_ShouldShowOwnSumAndNoneInTheCells', async ({
  mount,
  page,
}) => {
  await stubRetros(page);
  await stubUnit(page, 'tokens');
  await mount(view(tokenActions), open);
  const cells = page.getByTestId(ids.retroActionRow).locator('[data-cell="points"]');
  await expect(cells).toHaveText(['600k', 'Σ590k+1?', '?']);
  await expect(cells.nth(0).getByTestId(estimateTestIds.own)).toHaveText('600k');
  await expect(cells.nth(1).getByTestId(estimateTestIds.sum)).toHaveText('Σ590k');
  await expect(cells.nth(2).getByTestId(estimateTestIds.none)).toHaveText('?');
});

test('TokenActions_WhenProjectInTokens_ShouldHeadTheColumnEstimate', async ({ mount, page }) => {
  await stubRetros(page);
  await stubUnit(page, 'tokens');
  await mount(view(tokenActions), open);
  const table = page.getByTestId(ids.retroActionsTable);
  await expect(table.getByRole('columnheader', { name: 'Estimate', exact: true })).toBeVisible();
  await expect(table.getByRole('columnheader', { name: 'Pts', exact: true })).toHaveCount(0);
});

for (const [unit, says] of [
  ['tokens', 'carries an estimate and is pulled'],
  ['points', 'carries points and is pulled'],
] as const) {
  test(`TokenActions_WhenProjectIn_${unit}_ShouldSayWhatAnActionItemCarries`, async ({
    mount,
    page,
  }) => {
    await stubRetros(page);
    await stubUnit(page, unit);
    const component = await mount(view(tokenActions), open);
    await expect(component).toContainText(`It sits in the Stories backlog, ${says} into a sprint`);
  });
}

for (const theme of ['light', 'dark'] as const) {
  test(`TokenActions_WhenTitlesAreLong_ShouldNotCutAnEstimate_${theme}`, async ({
    mount,
    page,
  }) => {
    await page.setViewportSize({ width: 1440, height: 900 });
    await page.evaluate((value) => (document.documentElement.dataset.theme = value), theme);
    await stubRetros(page);
    await stubUnit(page, 'tokens');
    await mount(view(tokenLongTitles), open);
    const marks = page.getByTestId(estimateTestIds.mark);
    await expect(marks).toHaveCount(3);
    for (const mark of await marks.all()) {
      await expect(mark).toBeInViewport({ ratio: 1 });
    }
  });
}
