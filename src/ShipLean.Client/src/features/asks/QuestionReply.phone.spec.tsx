import { expect, test } from '@playwright/experimental-ct-react';
import type { Locator } from 'playwright';
import type { ItemAsksDto } from '@shiplean/core/api/asks';
import { RegionHarness } from './ct/RegionHarness';
import { waiting } from './ct/fixtures';
import { DecisionList } from './DecisionList';
import { QuestionList } from './QuestionList';
import type { AsksItem } from './regions';
import { asksTestIds as ids } from './testIds';

// On a phone an answer form opened under a question or a decision takes the row's content width. It once fell into
// the 30px label column (the grid-column shorthand of touch:col-span-1 reset col-start-2), so its options, textarea
// and Post button wrapped a word per line.

const item: AsksItem = {
  id: waiting.workItemId,
  projectId: 'p1',
  projectKey: 'SHIP',
  key: 'SHIP-141',
  type: { id: 'story', name: 'Story' },
};
const withOptions = (asks: ItemAsksDto): ItemAsksDto => {
  const copy = structuredClone(asks);
  const open = copy.questions.find((question) => question.state === 'open');
  if (open)
    open.options = ['Refuse (recommended)', 'Allow any language; the setting is only guidance'];
  return copy;
};
const widthOf = async (locator: Locator) => (await locator.boundingBox())!.width;

test('QuestionReply_OnAPhone_ShouldTakeTheRowsFullWidth', async ({ mount, page }) => {
  expect(page.viewportSize()?.width, 'runs only in the CT phone project').toBe(390);
  const asks = withOptions(waiting);
  await mount(
    <RegionHarness>
      <QuestionList item={item} asks={asks} />
    </RegionHarness>,
  );
  const row = page
    .getByTestId(ids.questionRow)
    .filter({ has: page.getByTestId(ids.questionReply) })
    .first();
  await row.getByTestId(ids.questionReply).click();
  const rowWidth = await widthOf(row);
  const form = row.getByTestId(ids.questionReplyInput).locator('xpath=..');
  expect(await widthOf(form)).toBeGreaterThan(rowWidth * 0.8);
  expect(await widthOf(row.getByTestId(ids.questionReplyInput))).toBeGreaterThan(rowWidth * 0.7);
  expect(await widthOf(row.getByTestId(ids.questionQuickAnswer).first())).toBeGreaterThan(
    rowWidth * 0.4,
  );
  expect(await widthOf(row.getByTestId(ids.questionReplyPost))).toBeGreaterThan(60);
});

test('DecisionChange_OnAPhone_ShouldTakeTheRowsFullWidth', async ({ mount, page }) => {
  expect(page.viewportSize()?.width, 'runs only in the CT phone project').toBe(390);
  await mount(
    <RegionHarness>
      <DecisionList item={item} asks={waiting} />
    </RegionHarness>,
  );
  const row = page
    .getByTestId(ids.decisionRow)
    .filter({ has: page.getByTestId(ids.decisionChangeButton) })
    .first();
  await row.getByTestId(ids.decisionChangeButton).click();
  const rowWidth = await widthOf(row);
  expect(await widthOf(row.getByTestId(ids.decisionChange))).toBeGreaterThan(rowWidth * 0.8);
  expect(await widthOf(row.getByTestId(ids.changeOption).first())).toBeGreaterThan(0);
});
