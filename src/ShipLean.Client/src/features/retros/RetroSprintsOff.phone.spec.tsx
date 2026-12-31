import { expect, test } from '@playwright/experimental-ct-react';
import type { Page } from 'playwright';
import { AppRoutes } from '../../AppRoutes';
import { stubShell } from '../../pages/screenshots/shellStub';
import { stubSprintsOff } from '../shell/shellFixtures';
import { insightsWeeks, retroSearch, stubRetros } from './ct/retroFixtures';
import { retrosTestIds as ids } from './testIds';

// The Retrospectives section on a phone with the project's sprints setting off (SHIP-810).

const at = (route: string) => ({ hooksConfig: { route } });
const insights = '/p/SHIP/retros/insights';
const theme = insightsWeeks.themes[0].theme;
const sprint = retroSearch.selected!.sprint!;

async function stub(page: Page) {
  await stubShell(page);
  const retros = await stubRetros(page);
  await stubSprintsOff(page);
  return retros;
}

test('RangeSheet_WhenSprintsOff_ShouldOfferOnlyWeeks', async ({ mount, page }) => {
  await stub(page);
  await mount(<AppRoutes />, at(`${insights}?range=all&sheet=range`));

  await expect(page.getByTestId(ids.retroInsightsRange)).toContainText('Last 6 weeks');
  await expect(page.getByTestId(ids.retroInsightsRangeGroup)).toHaveCount(1);
  await expect(page.getByTestId(ids.retroInsightsRangeOption)).toHaveText([
    '✓Last 6 weeks',
    'Last 12 weeks',
  ]);
  await expect(page.getByTestId(ids.retroInsightsRangeGroup).locator('..')).not.toContainText(
    /sprint/i,
  );
});

test('DefinitionsSheet_WhenSprintsOff_ShouldNameNoSprint', async ({ mount, page }) => {
  await stub(page);
  await mount(<AppRoutes />, at(`${insights}?sheet=defs:nosprint`));

  const entries = page.getByTestId(ids.retroInsightsDefsEntry);
  await expect(entries.first()).toBeVisible();
  await expect(entries.first().locator('..')).toContainText('Worked out from every week');
  await expect(entries.first().locator('..')).not.toContainText(/sprint/i);
});

test('ThemeSheet_WhenSprintsOff_ShouldNotSayAMentionHasNoSprint', async ({ mount, page }) => {
  await stub(page);
  await page.route(
    (url) => /^\/api\/projects\/[^/]+\/retros$/.test(url.pathname),
    (route) =>
      route.fulfill({
        status: 200,
        contentType: 'application/json',
        body: JSON.stringify({
          ...retroSearch,
          rows: [{ ...retroSearch.rows[0], sprint: null }, retroSearch.rows[1]],
        }),
      }),
  );
  await mount(<AppRoutes />, at(`${insights}?sheet=theme:${theme.id}`));

  const mentions = page.getByTestId(ids.retroThemeSheetMention);
  await expect(mentions).toHaveCount(2);
  await expect(mentions.first()).not.toContainText(/sprint/i);
  await expect(mentions.last()).toContainText(retroSearch.rows[1].sprint!.name);
});

test('RetroSearchPhone_WhenSprintsOff_ShouldHaveNoSprintFilterOrLink', async ({ mount, page }) => {
  const retros = await stub(page);
  await mount(<AppRoutes />, at(`/p/SHIP/retros?sprint=${sprint.id}&noSprint=true`));

  const filter = page.getByTestId(ids.retrosFilterOpen);
  await expect(filter).toHaveAttribute('data-count', '0');
  await expect(page.getByTestId(ids.retrosChip)).toHaveCount(0);
  await expect.poll(() => retros.reads('/retros').at(-1)?.query).toBe('');

  await filter.click();
  await expect(page.getByTestId(ids.retrosFilterUnthemed)).toBeVisible();
  await expect(page.getByTestId(ids.retrosFilterSprint)).toHaveCount(0);
  await expect(page.getByTestId(ids.retrosFilterNosprint)).toHaveCount(0);
});

test('OpenRetroPhone_WhenSprintsOff_ShouldNameTheSprintWithoutALink', async ({ mount, page }) => {
  await stub(page);
  await mount(<AppRoutes />, at(`/p/SHIP/retros?selected=${retroSearch.selected!.id}`));

  const view = page.getByTestId(ids.retrosOpenRetro);
  await expect(view).toContainText(sprint.name);
  await expect(view.locator('a[href*="/sprints/"]')).toHaveCount(0);
});

test('DefinitionsSheet_WhenSprintsOffAndStillLoading_ShouldSpeakOfWeeks', async ({
  mount,
  page,
}) => {
  await stub(page);
  // Never answered: the sheet has only the setting to go by.
  await page.route(
    (url) => url.pathname.endsWith('/retros/insights'),
    () => undefined,
  );
  await mount(<AppRoutes />, at(`${insights}?sheet=defs`));

  const entries = page.getByTestId(ids.retroInsightsDefsEntry);
  await expect(entries.first().locator('..')).toContainText('Worked out from every week');
  await expect(entries.first().locator('..')).not.toContainText(/sprint/i);
});
