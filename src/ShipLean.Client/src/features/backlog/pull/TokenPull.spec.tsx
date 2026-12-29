import { expect, test } from '@playwright/experimental-ct-react';
import { TOKEN_SAMPLES, withTokens } from '../../../components/estimate/ct/tokenSamples';
import { componentTestIds } from '../../../components/testIds';
import { PROJECT } from '../ct/fixtures';
import { PullLineHarness } from '../ct/PullLineHarness';
import { stubBacklog } from '../ct/stubApi';
import { tokenPlanningView } from '../planning/tokenPlanningView';
import { backlogTestIds as ids } from '../testIds';

const route = { hooksConfig: { route: '/p/SHIP/backlogs/stories?mode=planning' } };

// The Forecast switch is gone in a token project, so the line shows whether or not the forecast was left on.
for (const forecast of [false, true]) {
  test(`Line_startsAtTheTop_drags_andTotalsTokens_withForecast_${forecast}`, async ({
    mount,
    page,
  }) => {
    const server = await stubBacklog(page, tokenPlanningView());
    await mount(<PullLineHarness project={PROJECT} forecast={forecast} />, route);
    const row = (key: string) => page.getByTestId(ids.row).and(page.locator(`[data-key="${key}"]`));
    const line = page.getByTestId(ids.pullLine);
    const sum = page.getByTestId(ids.pullSum);

    await expect(line).toHaveCount(1);
    await expect(sum).toHaveText('0 tokens');
    await expect(page.getByTestId(ids.pullGo)).toBeDisabled();
    await expect(page.getByTestId(ids.pullTarget)).toHaveValue('sp25');
    await expect(line.getByTestId(componentTestIds.capacityBar)).toHaveCount(0);
    const top = (await line.boundingBox())!;
    expect(top.y + top.height).toBeLessThanOrEqual((await row('SHIP-170').boundingBox())!.y + 1);

    const dragTo = async (key: string) => {
      const from = (await page.getByTestId(ids.pullGrip).boundingBox())!;
      const to = (await row(key).boundingBox())!;
      await page.mouse.move(from.x + from.width / 2, from.y + from.height / 2);
      await page.mouse.down();
      await page.mouse.move(to.x + to.width / 2, to.y + to.height * 0.85, { steps: 12 });
      await page.mouse.up();
    };
    const content = page.getByTestId(ids.pullContent);
    const chip = content.getByText('1 not estimated, counted as 0');

    await dragTo('SHIP-172');
    await expect(content).toContainText('3 items · 105k +4? tokens, into');
    await expect(chip).toBeVisible();

    await dragTo('SHIP-171');
    await expect(content).toContainText('2 items · 105k +1? tokens, into');
    await expect(chip).toHaveCount(0);
    await expect(sum).toHaveText('105k +1? tokens');

    // Another sprint keeps the line where it was dragged: tokens have no automatic cut to go back to.
    await page.getByTestId(ids.pullTarget).selectOption('sp26');
    await expect(sum).toHaveText('105k +1? tokens');
    await expect(sum).toHaveAttribute('data-over', 'false');
    await expect(page.getByTestId(ids.pullReset)).toHaveCount(0);
    await page.getByTestId(ids.pullGo).click();
    await expect.poll(() => server.bulks.length).toBe(1);
    expect(server.bulks[0].items.map((item) => item.id)).toEqual(['id-SHIP-170', 'id-SHIP-171']);
  });
}

test('Line_overRowsWithNothingEstimated_saysAQuestionMark', async ({ mount, page }) => {
  const view = tokenPlanningView();
  await stubBacklog(page, {
    ...view,
    sections: view.sections.map((section) => ({
      ...section,
      rows: section.rows.map((row) => withTokens(row, TOKEN_SAMPLES.none)),
    })),
  });
  await mount(<PullLineHarness project={PROJECT} forecast={false} />, route);
  const sum = page.getByTestId(ids.pullSum);

  // No row taken is nothing, not unknown.
  await expect(sum).toHaveText('0 tokens');
  await page.getByTestId(ids.pullGrip).press('Alt+ArrowDown');
  await page.getByTestId(ids.pullGrip).press('Alt+ArrowDown');
  await page.getByTestId(ids.pullGrip).press('Alt+ArrowDown');

  await expect(page.getByTestId(ids.pullContent)).toContainText('3 items · ? tokens, into');
  await expect(sum).toHaveText('? tokens');
});
