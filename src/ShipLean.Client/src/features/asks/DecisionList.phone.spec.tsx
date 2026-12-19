import { expect, test } from '@playwright/experimental-ct-react';
import type { ItemAsksDto } from '@shiplean/core/api/asks';
import { DecisionList } from './DecisionList';
import type { AsksItem } from './regions';
import { asksTestIds as ids } from './testIds';
import { waiting } from './ct/fixtures';
import { RegionHarness } from './ct/RegionHarness';

// On a phone an open decision's actions take their own line under the question, so the question keeps the row's
// width instead of wrapping one word per line beside the buttons.

const itemFor = (asks: ItemAsksDto): AsksItem => ({
  id: asks.workItemId,
  projectId: 'p1',
  projectKey: 'SHIP',
  key: 'SHIP-141',
  type: { id: 'story', name: 'Story' },
});

test('DecisionRow_OnAPhone_ShouldPutTheActionsUnderTheQuestion', async ({ mount, page }) => {
  expect(page.viewportSize()?.width, 'runs only in the CT phone project').toBe(390);
  await mount(
    <RegionHarness>
      <DecisionList item={itemFor(waiting)} asks={waiting} />
    </RegionHarness>,
  );
  const row = page
    .getByTestId(ids.decisionRow)
    .filter({ has: page.getByTestId(ids.decisionConfirm) })
    .first();
  const question = await row.getByTestId(ids.decisionQuestion).boundingBox();
  const confirm = await row.getByTestId(ids.decisionConfirm).boundingBox();
  const rowBox = await row.boundingBox();
  expect(question && confirm && rowBox).toBeTruthy();
  expect(confirm!.y).toBeGreaterThanOrEqual(question!.y + question!.height - 1);
  expect(question!.width).toBeGreaterThan(rowBox!.width * 0.6);
});
