import { expect, test } from '@playwright/experimental-ct-react';
import { estimateTestIds } from '../../../components/estimate/testIds';
import { TaskboardSlot } from '../../../slots/TaskboardSlot';
import { taskboardTestIds as ids } from '../testIds';
import { PROJECT, SPRINT, SPRINTS } from './fixtures';
import { expectInside } from './expectInside';
import { VIEW } from './fixtures';
import { stubTaskboard } from './stubApi';
import { stubTokenProject, TOKEN_VIEW, withLongTitles } from './tokenFixtures';

const route = { hooksConfig: { route: '/p/SHIP/sprints/s24/taskboard' } };
const slot = <TaskboardSlot project={PROJECT} sprint={SPRINT} sprints={SPRINTS} />;

test('TokenTaskboard_WhenOnPhone_ShouldShowMarksAndSpeakOfTokens', async ({ mount, page }) => {
  await stubTaskboard(page, TOKEN_VIEW, { holdLaterReads: true });
  await stubTokenProject(page);
  await mount(slot, route);

  const story = page.locator(`[data-testid="${ids.lane}"][data-row="id-SHIP-141"]`).first();
  await expect(story.getByTestId(ids.rowPoints)).toHaveText('Σ180k+1?');
  const unparented = page.locator(`[data-testid="${ids.lane}"][data-row="unparented"]`).first();
  await expect(unparented.getByTestId(ids.rowCount)).toHaveText('1 task · not in total');

  await page
    .locator(`[data-testid="${ids.card}"][data-key="SHIP-173"]`)
    .getByTestId(ids.cardActions)
    .tap();
  const sheet = page.getByRole('dialog');
  await sheet.locator('[data-action-id="story"]').tap();
  await expect(sheet.getByTestId(ids.storyNoParent)).toContainText(
    "Unparented: not in the sprint's total",
  );
});

for (const width of [390, 320]) {
  test(`TokenTaskboard_WhenMarksAreLongAt${width}_ShouldNotCutThemOff`, async ({ mount, page }) => {
    await page.setViewportSize({ width, height: 844 });
    const long = {
      own: 123_000_000,
      childSum: 456_000_000,
      left: 0,
      unestimated: 0,
      sumOver: true,
    };
    const view = withLongTitles({
      ...TOKEN_VIEW,
      rows: TOKEN_VIEW.rows.map((row) => ({
        ...row,
        parent: row.parent && { ...row.parent, tokens: long },
      })),
    });
    await stubTaskboard(page, view, { holdLaterReads: true });
    await stubTokenProject(page);
    await mount(slot, route);

    const header = page
      .locator(`[data-testid="${ids.lane}"][data-row="id-SHIP-141"]`)
      .first()
      .getByTestId(ids.rowHeader);
    const mark = header.getByTestId(estimateTestIds.mark);
    await expect(mark).toHaveText('123mΣ456m');
    await expectInside(header, mark);
  });
}

for (const width of [390, 320]) {
  test(`Taskboard_WhenStoryTitleIsLongAt${width}_ShouldNotCutOffThePoints`, async ({
    mount,
    page,
  }) => {
    await page.setViewportSize({ width, height: 844 });
    await stubTaskboard(page, withLongTitles(VIEW), { holdLaterReads: true });
    await mount(slot, route);

    const header = page
      .locator(`[data-testid="${ids.lane}"][data-row="id-SHIP-141"]`)
      .first()
      .getByTestId(ids.rowHeader);
    const points = header.getByTestId(ids.rowPoints);
    await expect(points).toContainText('pts');
    await expectInside(header, points);
  });
}
