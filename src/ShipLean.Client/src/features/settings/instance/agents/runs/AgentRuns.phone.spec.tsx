import { expect, test } from '@playwright/experimental-ct-react';
import { settingsTestIds as ids } from '../../../testIds';
import { AgentRuns } from './AgentRuns';
import { agentRunsPage } from './ct/runsFixtures';

test('AgentRuns_OnAPhone_ShouldShowEachRunAsACardWithoutScrollingSideways', async ({
  mount,
  page,
}) => {
  await page.route('**/api/instance/agent-connections', (route) => route.fulfill({ json: [] }));
  await page.route('**/api/instance/agent-runs', (route) => route.fulfill({ json: agentRunsPage }));
  const view = await mount(<AgentRuns />);
  await expect(view.getByTestId(ids.agentRunsRow)).toHaveCount(5);
  const sizes = await page.evaluate(() => ({
    scroll: document.documentElement.scrollWidth,
    client: document.documentElement.clientWidth,
  }));
  expect(sizes.scroll).toBeLessThanOrEqual(sizes.client);
});
