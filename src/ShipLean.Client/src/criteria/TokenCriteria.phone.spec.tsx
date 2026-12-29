import { expect, test } from '@playwright/experimental-ct-react';
import { criteriaTestIds as ids } from '../features/criteria/testIds';
import { CriteriaBuilderHarness } from './ct/CriteriaBuilderHarness';

test('CriteriaBuilder_WhenPhoneAndASavedPointsClause_ShouldShowTheNoteInFull', async ({
  mount,
  page,
}) => {
  await page.route('**/api/projects/by-key/SHIP', (route) =>
    route.fulfill({ json: { id: 'p1', key: 'SHIP', estimateUnit: 'tokens' } }),
  );
  await mount(
    <CriteriaBuilderHarness
      initial={{ match: 'all', clauses: [{ field: 'points', op: '>', value: 3 }] }}
    />,
    { hooksConfig: { route: '/p/SHIP/backlog' } },
  );

  const note = page.getByTestId(ids.hiddenNote);
  await expect(note).toBeVisible();
  await expect(note).toHaveText('Hidden while estimates are in tokens.');
  await expect(note).toBeInViewport({ ratio: 1 });
  await expect(page.getByTestId(ids.field)).toHaveAccessibleDescription(
    'Hidden while estimates are in tokens.',
  );
});
