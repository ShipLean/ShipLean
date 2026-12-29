import { expect, test } from '@playwright/experimental-ct-react';
import type { CriteriaJson } from '@shiplean/core/api/persisted';
import { criteriaTestIds as ids } from '../features/criteria/testIds';
import { CriteriaBuilderHarness } from './ct/CriteriaBuilderHarness';
import { criteriaHarnessTestIds as harness } from './ct/harnessIds';

const INVALID = 'The value is not valid for Estimate.';
const hooksConfig = { route: '/p/SHIP/backlog' };

const one = (field: string, value: number | null): CriteriaJson => ({
  match: 'all',
  clauses: [{ field, op: '>', value }],
});

interface Routable {
  route(
    url: string,
    handler: (route: { fulfill(response: { json: unknown }): Promise<void> }) => Promise<void>,
  ): Promise<unknown>;
}

const project = (page: Routable, estimateUnit: 'points' | 'tokens') =>
  page.route('**/api/projects/by-key/SHIP', (route) =>
    route.fulfill({ json: { id: 'p1', key: 'SHIP', estimateUnit } }),
  );

const fieldOption = (value: string) => `option[value="${value}"]`;

test('CriteriaBuilder_WhenTokenProject_ShouldBuildAnEstimateClause', async ({ mount, page }) => {
  await project(page, 'tokens');
  await mount(<CriteriaBuilderHarness initial={one('priority', 1)} />, { hooksConfig });
  const field = page.getByTestId(ids.field);
  await expect(field.locator(fieldOption('estimateTokens'))).toHaveText('Estimate');
  await expect(field.locator(fieldOption('points'))).toHaveCount(0);

  await field.selectOption('estimateTokens');
  await page.getByTestId(ids.op).selectOption('>');
  await page.getByTestId(ids.value).pressSequentially('100k');

  await expect(page.getByTestId(ids.value)).toHaveValue('100k');
  await expect(page.getByTestId(ids.chips)).toHaveText('Estimate > 100k');
  await expect(page.getByTestId(harness.ctEmitted)).toHaveText(
    JSON.stringify(one('estimateTokens', 100_000)),
  );
  await expect(page.getByTestId(ids.error)).toHaveCount(0);
});

test('CriteriaBuilder_WhenEstimateIsNotANumber_ShouldRefuseIt', async ({ mount, page }) => {
  await project(page, 'tokens');
  await mount(<CriteriaBuilderHarness initial={one('estimateTokens', 60_000)} />, {
    hooksConfig,
  });
  const value = page.getByTestId(ids.value);
  await expect(value).toHaveValue('60k');

  await value.fill('1,5k');

  await expect(value).toHaveValue('1,5k');
  await expect(value).toHaveAttribute('aria-invalid', 'true');
  await expect(page.getByTestId(ids.error)).toHaveText(INVALID);
});

test('CriteriaBuilder_WhenEstimateList_ShouldTakeEachNumber', async ({ mount, page }) => {
  await project(page, 'tokens');
  await mount(
    <CriteriaBuilderHarness
      initial={{ match: 'all', clauses: [{ field: 'estimateTokens', op: 'in', value: [] }] }}
    />,
    { hooksConfig },
  );
  const value = page.getByTestId(ids.value);

  await value.fill('60k,12,400, 1.25m');
  await value.blur();

  await expect(value).toHaveValue('60k, 12.4k, 1.25m');
  await expect(page.getByTestId(harness.ctEmitted)).toContainText('[60000,12400,1250000]');
  await expect(page.getByTestId(ids.error)).toHaveCount(0);
});

test('CriteriaBuilder_WhenTokenProjectHasASavedPointsClause_ShouldNoteItAndRemoveIt', async ({
  mount,
  page,
}) => {
  await project(page, 'tokens');
  await mount(<CriteriaBuilderHarness initial={one('points', 3)} />, { hooksConfig });
  const field = page.getByTestId(ids.field);

  await expect(field).toHaveValue('points');
  await expect(field.locator(fieldOption('points'))).toHaveText('Story points');
  const note = page.getByTestId(ids.hiddenNote);
  await expect(note).toBeVisible();
  await expect(note).toHaveText('Hidden while estimates are in tokens.');
  await expect(field).toHaveAccessibleDescription('Hidden while estimates are in tokens.');
  await page.getByTestId(ids.remove).click();

  await expect(page.getByTestId(ids.clause)).toHaveCount(0);
  await expect(page.getByTestId(harness.ctEmitted)).toHaveText(
    JSON.stringify({ match: 'all', clauses: [] }),
  );
});

test('CriteriaBuilder_WhenPointsProjectHasASavedEstimateClause_ShouldNoteIt', async ({
  mount,
  page,
}) => {
  await project(page, 'points');
  await mount(<CriteriaBuilderHarness initial={one('estimateTokens', 60_000)} />, {
    hooksConfig,
  });
  const field = page.getByTestId(ids.field);

  await expect(field).toHaveValue('estimateTokens');
  await expect(field.locator(fieldOption('estimateTokens'))).toHaveText('Estimate');
  await expect(page.getByTestId(ids.hiddenNote)).toBeVisible();
  await expect(page.getByTestId(ids.hiddenNote)).toHaveText(
    'Hidden while estimates are in points.',
  );
  await expect(field.locator(fieldOption('points'))).toHaveText('Story points');
});
