import { expect, test } from '@playwright/experimental-ct-react';
import { LevelHarness } from '../features/backlog/ct/LevelHarness';
import { backlogView, PROJECT, ROWS } from '../features/backlog/ct/fixtures';
import { EPIC_ROWS, FEATURE_ROWS, levelView } from '../features/backlog/ct/levelFixtures';
import { stubBacklog } from '../features/backlog/ct/stubApi';
import { stubLevel } from '../features/backlog/ct/stubLevels';
import { ListMode } from '../features/backlog/list/ListMode';
import { backlogTestIds } from '../features/backlog/testIds';
import { criteriaTestIds as ids } from '../features/criteria/testIds';

// The filter builder on the three backlogs while sprints are off. A backlog's filter lives only on the open page, so
// one that names a sprint is one built before sprints were turned off.

for (const level of ['stories', 'features', 'epics'] as const) {
  test(`BacklogFilter_WhenSprintsOffOnThe_${level}_Backlog_ShouldOfferNoSprintAndKeepAClauseOnOne`, async ({
    mount,
    page,
  }) => {
    if (level === 'stories') await stubBacklog(page, backlogView(ROWS));
    else await stubLevel(page, levelView(level, level === 'features' ? FEATURE_ROWS : EPIC_ROWS));
    let sprintsEnabled = true;
    await page.route('**/api/projects', (route) =>
      route.fulfill({ json: [{ id: 'p1', key: 'SHIP', name: 'Shipping', sprintsEnabled }] }),
    );
    // The page is mounted with no /p/:key route, so the current project is the most recent one.
    await page.route('**/api/me/preferences/recentProjects', (route) =>
      route.fulfill({ json: { key: 'recentProjects', json: ['p1'] } }),
    );
    await mount(
      level === 'stories' ? (
        <ListMode project={PROJECT} />
      ) : (
        <LevelHarness project={PROJECT} level={level} />
      ),
      { hooksConfig: { route: `/p/SHIP/backlogs/${level}` } },
    );
    await page.getByTestId(backlogTestIds.filterButton).click();
    const first = page.getByTestId(ids.field).first();
    await first.selectOption('sprint');
    await page.getByTestId(ids.op).selectOption('isEmpty');

    sprintsEnabled = false;
    // Coming back to the tab reads the projects again, as after an admin's change.
    await page.evaluate(() => window.dispatchEvent(new Event('visibilitychange')));

    await expect(page.getByTestId(ids.hiddenNote)).toHaveText('Ignored while sprints are off.');
    await expect(first).toHaveValue('sprint');
    await expect(page.getByTestId(ids.error)).toHaveCount(0);
    await expect(page.getByTestId(backlogTestIds.filterError)).toHaveCount(0);
    await page.getByTestId(ids.add).click();
    const added = page.getByTestId(ids.field).nth(1);
    await expect(added.locator('option[value="priority"]')).toHaveCount(1);
    await expect(added.locator('option[value="sprint"]')).toHaveCount(0);
  });
}
