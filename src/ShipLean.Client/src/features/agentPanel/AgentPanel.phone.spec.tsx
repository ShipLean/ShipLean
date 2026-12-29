import { expect, test } from '@playwright/experimental-ct-react';
import { mei, story } from '../workItem/ct/fixtures';
import { stubApi } from '../workItem/ct/stubApi';
import { stubComments } from '../workItem/ct/stubDetails';
import { WorkItemDetailsHarness } from '../workItem/ct/WorkItemDetailsHarness';
import { canStart, endedSession, panelWith } from './ct/fixtures';
import { agentPanelTestIds as ids } from './testIds';

test('AgentPanel_WhenOnAPhone_ShouldWrapTheResult', async ({ mount, page }) => {
  // The longest a name gets (100 characters) with nowhere to break, on the current session and on an earlier one.
  const automationResult = {
    ok: false,
    text: `The agent asked for “${'Waiting'.repeat(15).slice(0, 100)}”, which is not a state of this User Story. The item stayed in Active.`,
  };
  const session = (id: string) =>
    endedSession(id, {
      connectionName: 'Release notes and changelog agent',
      automationResult,
    });
  await stubApi(page, story);
  await stubComments(page, mei, []);
  await page.route('**/api/work-items/*/agent-sessions', (route) =>
    route.fulfill({ json: panelWith([session('s2'), session('s1')], canStart) }),
  );
  const screen = await mount(<WorkItemDetailsHarness itemKey="SHIP-141" />, {
    hooksConfig: { route: '/p/SHIP/items/SHIP-141' },
  });

  const results = screen.getByTestId(ids.result);
  await expect(results).toHaveCount(2);
  const panel = await screen.getByTestId(ids.panel).boundingBox();
  expect(panel!.x + panel!.width).toBeLessThanOrEqual(390);
  for (const result of await results.all()) {
    const size = await result.evaluate((node) => ({
      overflow: node.scrollWidth - node.clientWidth,
      height: node.clientHeight,
    }));
    expect(size.overflow).toBe(0);
    expect(size.height).toBeGreaterThan(50);
    const box = await result.boundingBox();
    expect(box!.x + box!.width).toBeLessThanOrEqual(panel!.x + panel!.width);
  }
  // The fold arrow of an earlier session stays beside its header, not alone on the line above.
  const fold = screen.getByTestId(ids.earlierSession);
  const summary = await fold.locator('summary').boundingBox();
  const name = await fold.getByTestId(ids.connection).boundingBox();
  expect(name!.y - summary!.y).toBeLessThan(10);
});
