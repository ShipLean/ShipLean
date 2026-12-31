import { expect, test } from '@playwright/experimental-ct-react';
import ready from '../../../../ShipLean.TestSupport/DtoFixtures/demos/sprint-demo-ready.json' with { type: 'json' };
import type { ProjectDto } from '@shiplean/core/api/projects';
import type { SprintDto } from '@shiplean/core/api/sprints';
import { DemoPanelHarness } from './ct/DemoPanelHarness';
import { demosTestIds as ids } from './testIds';

const project = { id: 'p1', key: 'SHIP', role: 'member' } as ProjectDto;
const sprint = { id: ready.sprintId, name: 'Sprint 24' } as SprintDto;

// The pieces it shares with a Feature's demo take their words from the tab: these are the sprint's.
test('SprintDemoTab_WhenOpened_ShouldBeUnchanged', async ({ mount, page }) => {
  await page.route('**/api/sprints/*/demo', (route) => route.fulfill({ json: ready }));
  const component = await mount(<DemoPanelHarness project={project} sprint={sprint} />);

  const band = component.getByTestId(ids.demoStatusBand);
  await expect(band).toContainText('Ready');
  await expect(band.getByTestId(ids.demoStatusMessage)).toHaveText(
    `The demo for ${ready.sprintName} is ready.`,
  );
  await expect(band).toContainText(ready.video.deliveredLabel);
  await expect(band.getByTestId(ids.demoCreate)).toHaveText('Remake demo');
  await expect(component.getByTestId(ids.demoChapter)).toHaveCount(ready.chapters.length);
  await expect(component.getByTestId(ids.demoFeature)).toHaveCount(ready.features.length);
  await expect(component.getByTestId(ids.demoScript)).toBeVisible();
});
