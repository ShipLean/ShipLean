import { expect, test } from '@playwright/experimental-ct-react';
import { estimateTestIds } from '../../../components/estimate/testIds';
import { BoardHarness } from '../ct/BoardHarness';
import { storiesBoard } from '../ct/fixtures';
import { stubBoard } from '../ct/stubApi';
import { boardTestIds as ids } from '../testIds';

test('BoardToolbar_WhenTokenProjectOnAPhone_ShouldShowTokensLeft', async ({ mount, page }) => {
  await stubBoard(page, {
    ...storiesBoard(),
    openPoints: 0,
    tokens: { total: 900_000, left: 390_000, unestimated: 0 },
  });
  await mount(<BoardHarness />, { hooksConfig: { route: '/p/SHIP/boards/stories' } });

  const summary = page.getByTestId(ids.summary);
  await expect(summary).toHaveText('8 open · 390k tokens left');
  await expect(summary.getByTestId(estimateTestIds.total)).toHaveAttribute(
    'title',
    '390,000 tokens',
  );
});
