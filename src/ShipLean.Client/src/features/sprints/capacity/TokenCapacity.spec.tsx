import { expect, test } from '@playwright/experimental-ct-react';
import { pagesTestIds } from '../../pages/testIds';
import { RouteHistoryHarness } from '../../../pages/ct/RouteHistoryHarness';
import { routeHistoryIds } from '../../../pages/ct/routeHistoryIds';
import { SHELL_SPRINTS, stubShell } from '../../../pages/screenshots/shellStub';

// The Capacity address in a project that estimates in tokens (SHIP-177 D18): it opens the sprint's Backlog.

const sprintPath = `/p/SHIP/sprints/${SHELL_SPRINTS[0]!.id}`;
const start = '/p/SHIP/sprints';

for (const unit of ['tokens', 'points'] as const) {
  const lands = unit === 'tokens' ? 'backlog' : 'capacity';
  test(`CapacityRoute_WhenProjectEstimatesIn_${unit}_ShouldOpen_${lands}`, async ({
    mount,
    page,
  }) => {
    const asked: string[] = [];
    page.on('request', (request) => asked.push(new URL(request.url()).pathname));
    await stubShell(page, { project: { estimateUnit: unit } });
    await mount(<RouteHistoryHarness to={`${sprintPath}/capacity`} />, {
      hooksConfig: { fullWindow: true, route: start },
    });
    const location = page.getByTestId(routeHistoryIds.location);
    await expect(location).toHaveText(start);

    await page.getByTestId(routeHistoryIds.go).click();

    await expect(location).toHaveText(`${sprintPath}/${lands}`);
    const screen = unit === 'tokens' ? pagesTestIds.sprintBacklogPage : pagesTestIds.capacityPage;
    await expect(page.getByTestId(screen)).toBeVisible();
    await page.waitForLoadState('networkidle');
    const capacity = asked.filter((path) => path.endsWith('/capacity') && path.startsWith('/api/'));
    expect(capacity.length > 0).toBe(unit === 'points');

    // The redirect replaces the address, so Back leaves in one step.
    await page.getByTestId(routeHistoryIds.back).click();
    await expect(location).toHaveText(start);
  });
}
