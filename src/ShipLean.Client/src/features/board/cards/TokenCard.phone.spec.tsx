import { expect, test } from '@playwright/experimental-ct-react';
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
    await expect(drawn.getByTestId(estimateTestIds.mark)).toHaveText('123mΣ456m');
    const box = (await drawn.boundingBox())!;
    expect(box.x + box.width).toBeLessThanOrEqual(390);
    for (const part of [
      drawn.getByTestId(estimateTestIds.mark),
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
