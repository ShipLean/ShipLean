import { expect, test } from '@playwright/experimental-ct-react';
import none from '../../../../ShipLean.TestSupport/DtoFixtures/demos/sprint-demo-none.json' with { type: 'json' };
import type { ProjectDto } from '@shiplean/core/api/projects';
import type { SprintDto } from '@shiplean/core/api/sprints';
import { DemoPanelHarness } from './ct/DemoPanelHarness';
import { demosTestIds as ids } from './testIds';

const project = { id: 'p1', key: 'SHIP', role: 'member', estimateUnit: 'tokens' } as ProjectDto;
const sprint = { id: none.sprintId, name: 'Sprint 24' } as SprintDto;

test('SprintDemoPanel_WhenProjectEstimatesInTokens_ShouldShowNoPointNumbers', async ({
  mount,
  page,
}) => {
  await page.route('**/api/sprints/*/demo', (route) => route.fulfill({ json: none }));
  await mount(<DemoPanelHarness project={project} sprint={sprint} />);

  await expect(page.getByTestId(ids.demoNumberFeaturesMoved)).toHaveText(
    `${none.numbers.featuresMoved}`,
  );
  await expect(page.getByTestId(ids.demoNumberCommitted)).toHaveCount(0);
  await expect(page.getByTestId(ids.demoNumberCompleted)).toHaveCount(0);
  await expect(page.getByTestId(ids.demoNumbers)).not.toContainText('Points');
});

test('SprintDemoPanel_WhenNoDemoInATokenProject_ShouldSayNothingOfVelocity', async ({
  mount,
  page,
}) => {
  await page.route('**/api/sprints/*/demo', (route) => route.fulfill({ json: none }));
  await mount(<DemoPanelHarness project={project} sprint={sprint} />);

  const band = page.getByTestId(ids.demoStatusBand);
  await expect(band).toContainText('background work that is never on a sprint).');
  await expect(band).not.toContainText('velocity');
});
