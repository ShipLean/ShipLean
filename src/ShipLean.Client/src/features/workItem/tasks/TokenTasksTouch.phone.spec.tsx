import { expect, test } from '@playwright/experimental-ct-react';
import { TOKEN_SAMPLES } from '../../../components/estimate/ct/tokenSamples';
import { estimateTestIds } from '../../../components/estimate/testIds';
import { priya, story } from '../ct/fixtures';
import { stubApi } from '../ct/stubApi';
import { WorkItemDetailsHarness } from '../ct/WorkItemDetailsHarness';
import { workItemTestIds as ids } from '../testIds';

const route = { hooksConfig: { route: '/p/SHIP/items/SHIP-141' } };

test('TaskRow_WhenTouch_ShouldPutTheEstimateAboveTheOwner', async ({ mount, page }) => {
  await stubApi(page, {
    ...story,
    tokens: TOKEN_SAMPLES.sumOnly,
    children: [
      {
        id: 't142',
        key: 'SHIP-142',
        type: { id: 'task', name: 'Task' },
        title: 'Wire the vault client so card tokens are requested before the order is placed',
        state: { id: 's-t-active', name: 'In Progress', category: 'inProgress' },
        assignee: priya,
        points: null,
        tokens: { ...TOKEN_SAMPLES.sumOnly, childSum: 1_250_000, unestimated: 12 },
      },
    ],
  });
  const screen = await mount(<WorkItemDetailsHarness itemKey="SHIP-141" />, route);

  const row = screen.getByTestId(ids.taskRow);
  const box = async (id: string) => (await row.getByTestId(id).boundingBox())!;
  const mark = await box(estimateTestIds.mark);
  const owner = (await row.locator(':scope > :last-child').boundingBox())!;
  const title = await box(ids.taskOpen);
  const state = await box(ids.taskState);
  const rowBox = (await row.boundingBox())!;
  expect(mark.y + mark.height).toBeLessThanOrEqual(owner.y);
  expect(Math.abs(mark.x + mark.width - (owner.x + owner.width))).toBeLessThanOrEqual(1);
  expect(title.x + title.width).toBeLessThanOrEqual(mark.x);
  expect(state.y).toBeGreaterThanOrEqual(title.y + title.height - 1);
  expect(mark.x + mark.width).toBeLessThanOrEqual(rowBox.x + rowBox.width);
  expect(await row.evaluate((el) => el.scrollWidth <= el.clientWidth)).toBe(true);
});
