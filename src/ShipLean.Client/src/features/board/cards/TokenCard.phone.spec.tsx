import { expect, test } from '@playwright/experimental-ct-react';
import { componentTestIds } from '../../../components/testIds';
import { withTokens } from '../../../components/estimate/ct/tokenSamples';
import { estimateTestIds } from '../../../components/estimate/testIds';
import { touchTestIds } from '../../../touch/testIds';
import { BoardHarness } from '../ct/BoardHarness';
import { card, cell, featuresBoard, lane, TOM } from '../ct/fixtures';
import { stubBoard } from '../ct/stubApi';
import { boardTestIds as ids } from '../testIds';

const LONGEST = {
  own: 123_000_000,
  childSum: 456_000_000,
  left: 0,
  unestimated: 0,
  sumOver: true,
};

for (const compact of [false, true]) {
  test(`TokenCard_WhenTheMarkIsLongOnAPhone_ShouldNotOverflow_compact_${compact}`, async ({
    mount,
    page,
  }) => {
    const long = withTokens(
      card({
        key: 'SHIP-12345',
        type: { id: 'feature', name: 'Feature' },
        health: 'atRisk',
        assignee: TOM,
      }),
      LONGEST,
    );
    const view = featuresBoard();
    await stubBoard(
      page,
      {
        ...view,
        lanes: [
          lane({
            id: 'lane-default',
            cardCount: 1,
            cells: view.columns.map((column, index) => cell(column.id, index === 0 ? [long] : [])),
          }),
        ],
      },
      {
        level: 'features',
        preferences: compact ? { 'view:board-cards:b-stories': 'compact' } : {},
      },
    );
    await mount(<BoardHarness level="features" />, {
      hooksConfig: { route: '/p/SHIP/boards/features' },
    });

    const drawn = page.getByTestId(ids.card);
    await expect(drawn).toHaveAttribute('data-compact', String(compact));
    await expect(drawn.getByTestId(estimateTestIds.mark)).toHaveText('123mΣ456m');
    const box = (await drawn.boundingBox())!;
    expect(box.x + box.width).toBeLessThanOrEqual(390);
    for (const part of [
      drawn.getByTestId(estimateTestIds.mark),
      drawn.getByTestId(componentTestIds.avatar),
      drawn.getByTestId(touchTestIds.moreButton),
    ]) {
      const inner = (await part.boundingBox())!;
      expect(inner.x + inner.width).toBeLessThanOrEqual(box.x + box.width);
    }
    expect(
      await drawn.evaluate((element) => element.scrollWidth - element.clientWidth),
    ).toBeLessThanOrEqual(0);
  });
}

test('TokenCard_WhenOnlyTheMoreButtonWouldWrap_ShouldTakeTheMarkWithIt', async ({
  mount,
  page,
}) => {
  const item = withTokens(
    card({ key: 'SHIP-2943', type: { id: 'feature', name: 'Feature' }, health: 'atRisk' }),
    { own: 120_000, childSum: 165_000, left: 80_000, unestimated: 0, sumOver: true },
  );
  const view = featuresBoard();
  await stubBoard(
    page,
    {
      ...view,
      lanes: [
        lane({
          id: 'lane-default',
          cardCount: 1,
          cells: view.columns.map((column, index) => cell(column.id, index === 0 ? [item] : [])),
        }),
      ],
    },
    { level: 'features' },
  );
  await mount(<BoardHarness level="features" />, {
    hooksConfig: { route: '/p/SHIP/boards/features' },
  });
  const element = page.getByTestId(ids.card);
  const mark = element.getByTestId(estimateTestIds.mark);
  const more = element.getByTestId(touchTestIds.moreButton);
  const before = (await element.boundingBox())!;
  const health = (await element.getByTestId(ids.cardHealth).boundingBox())!;
  const markWidth = (await mark.boundingBox())!.width;
  const moreWidth = (await more.boundingBox())!.width;
  // 4px short of what one line needs (two 6px gaps, 9px of padding and border): the ⋯ no longer fits.
  const oneLine = health.x + health.width - before.x + 6 + markWidth + 6 + moreWidth + 9;
  await element.evaluate((node, width) => (node.style.width = `${width}px`), oneLine - 4);

  const box = (await element.boundingBox())!;
  const markBox = (await mark.boundingBox())!;
  const moreBox = (await more.boundingBox())!;
  expect(markBox.y).toBeGreaterThan(health.y + health.height - 1);
  expect(
    Math.abs(moreBox.y + moreBox.height / 2 - (markBox.y + markBox.height / 2)),
  ).toBeLessThanOrEqual(2);
  expect(box.x + box.width - (moreBox.x + moreBox.width)).toBeLessThanOrEqual(10);
});
