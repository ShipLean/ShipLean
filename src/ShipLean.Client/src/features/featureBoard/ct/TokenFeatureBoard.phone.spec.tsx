import { expect, test } from '@playwright/experimental-ct-react';
import { FeatureBoardSlot } from '../../../slots/FeatureBoardSlot';
import { PROJECT } from '../../taskboard/ct/fixtures';
import { expectInside } from '../../taskboard/ct/expectInside';
import { stubTokenProject, tokenTotal, withLongTitles } from '../../taskboard/ct/tokenFixtures';
import { taskboardTestIds } from '../../taskboard/testIds';
import { featureBoardTestIds as ids } from '../testIds';
import { PARENT_KEY } from './fixtures';
import { stubFeatureBoard } from './stubFeatureBoard';
import { TOKEN_PARENT_VIEW } from './tokenFixtures';

const route = { hooksConfig: { route: `/p/SHIP/items/${PARENT_KEY}/board` } };

for (const width of [390, 320]) {
  test(`TokenFeatureBoard_WhenOnPhoneAt${width}_ShouldShowTheWholeHeader`, async ({
    mount,
    page,
  }) => {
    await page.setViewportSize({ width, height: 844 });
    const view = {
      ...TOKEN_PARENT_VIEW,
      header: { ...TOKEN_PARENT_VIEW.header, tokens: tokenTotal(123_000_000, 100_500_000, 12) },
    };
    await stubFeatureBoard(page, view);
    await stubTokenProject(page);
    await mount(<FeatureBoardSlot project={PROJECT} itemKey={PARENT_KEY} />, route);

    const numbers = page.getByTestId(ids.points);
    await expect(numbers).toHaveText('123m +12? tokens, 101m left');
    const header = page.getByTestId(ids.header);
    expect(
      await header.evaluate((element) => element.scrollWidth - element.clientWidth),
    ).toBeLessThanOrEqual(0);
    for (const part of [numbers, page.getByTestId(ids.tasks)]) {
      const box = (await part.boundingBox())!;
      expect(box.x + box.width).toBeLessThanOrEqual(width);
    }
    const bar = page.getByTestId(ids.tasks).getByTestId(ids.pointsBar);
    expect((await bar.boundingBox())!.width).toBeGreaterThan(40);
  });
}

for (const width of [390, 320]) {
  test(`TokenFeatureBoard_WhenStoryTitleIsLongAt${width}_ShouldNotCutOffItsEstimate`, async ({
    mount,
    page,
  }) => {
    await page.setViewportSize({ width, height: 844 });
    await stubFeatureBoard(page, withLongTitles(TOKEN_PARENT_VIEW));
    await stubTokenProject(page);
    await mount(<FeatureBoardSlot project={PROJECT} itemKey={PARENT_KEY} />, route);

    const header = page
      .locator(`[data-testid="${taskboardTestIds.lane}"][data-collapsed="false"]`)
      .getByTestId(taskboardTestIds.rowHeader)
      .filter({ has: page.getByTestId(taskboardTestIds.rowPoints) })
      .first();
    await expectInside(header, header.getByTestId(taskboardTestIds.rowPoints));
  });
}
