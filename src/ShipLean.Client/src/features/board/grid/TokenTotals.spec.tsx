import { expect, test } from '@playwright/experimental-ct-react';
import { estimateTestIds } from '../../../components/estimate/testIds';
import { BoardHarness } from '../ct/BoardHarness';
import { storiesBoard } from '../ct/fixtures';
import { stubBoard } from '../ct/stubApi';
import { boardTestIds as ids } from '../testIds';

const route = { hooksConfig: { route: '/p/SHIP/boards/stories' } };

// The board's total is not the lanes' added up, so a total worked out in the client would show.
function tokenBoard() {
  const view = storiesBoard();
  return {
    ...view,
    openPoints: 0,
    tokens: { total: 900_000, left: 390_000, unestimated: 0 },
    lanes: view.lanes.map((lane) => ({
      ...lane,
      openPoints: 0,
      tokens:
        lane.id === 'lane-default'
          ? { total: 700_000, left: 310_000, unestimated: 2 }
          : { total: 200_000, left: 120_000, unestimated: 0 },
    })),
  };
}

test('BoardToolbar_WhenTokenProject_ShouldShowTokensLeft', async ({ mount, page }) => {
  await stubBoard(page, tokenBoard());
  await mount(<BoardHarness />, route);

  const summary = page.getByTestId(ids.summary);
  await expect(summary).toHaveText('8 open · 390k tokens left');
  await expect(summary.getByTestId(estimateTestIds.total)).toHaveAttribute(
    'title',
    '390,000 tokens',
  );
});

test('Lane_WhenTokenProject_ShouldShowItsTokensLeft', async ({ mount, page }) => {
  await stubBoard(page, tokenBoard());
  await mount(<BoardHarness />, route);

  await expect(page.getByTestId(ids.lanePoints)).toHaveText([
    '120k tokens left',
    '310k +2? tokens left',
  ]);
});
