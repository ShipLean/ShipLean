import { expect, test } from '@playwright/experimental-ct-react';
import { settingsTestIds as ids } from '../../testIds';
import { InstanceAgents } from './InstanceAgents';

// The Cursor add form on a phone (390 x 844): every field fits the screen, nothing scrolls sideways.

test('ConnectionForm_WhenCursorAddedOnAPhone_ShouldFitTheScreen', async ({ mount, page }) => {
  await page.route('**/api/instance/agent-connections', (route) => route.fulfill({ json: [] }));
  const view = await mount(<InstanceAgents />);
  await view.getByTestId(ids.agentsAdd).click();
  await view.getByTestId(ids.agentsTypeCursor).check();

  await expect(view.getByTestId(ids.agentsFormMaxLive)).toBeVisible();
  const overflow = await page.evaluate(
    () => document.documentElement.scrollWidth - document.documentElement.clientWidth,
  );
  expect(overflow).toBeLessThanOrEqual(0);
  for (const id of [
    ids.agentsFormKey,
    ids.agentsFormPool,
    ids.agentsFormAgentOrigin,
    ids.agentsFormSave,
  ]) {
    await expect(view.getByTestId(id)).toBeVisible();
    const box = await view.getByTestId(id).boundingBox();
    expect(box).not.toBeNull();
    expect(box!.x + box!.width).toBeLessThanOrEqual(390);
  }
});

test('ConnectionRow_WhenCursorOnAPhone_ShouldWrapTheEndpointInsideTheScreen', async ({
  mount,
  page,
}) => {
  const row = {
    id: 'c-2',
    type: 'cursor-cloud',
    name: 'Cursor · eu-build pool',
    receiverUrl: 'https://api.cursor.com',
    cursor: {
      apiOrigin: 'https://api.cursor.com',
      auth: 'serviceAccount',
      pool: 'eu-build-west-2-large-gpu-runners',
      defaultModel: 'claude-4.6-sonnet',
      agentOrigin: null,
      autoCreatePr: true,
      demoCapable: false,
      maxLiveSessionsPerProject: 5,
    },
    apiKeyLast4: '7f3a',
    createdAt: '2026-10-28T09:00:00Z',
    updatedAt: '2026-10-28T09:00:00Z',
    archivedAt: null,
  };
  await page.route('**/api/instance/agent-connections/c-2/health', (route) =>
    route.fulfill({
      json: {
        lastDeliveredAt: null,
        lastDeliveredLabel: null,
        failedLast24h: 0,
        lastFailedAt: null,
        lastFailedLabel: null,
        lastError: null,
      },
    }),
  );
  await page.route('**/api/instance/agent-connections', (route) => route.fulfill({ json: [row] }));
  const view = await mount(<InstanceAgents />);

  for (const id of [ids.agentsName, ids.agentsTypeBadge, ids.agentsEndpoint, ids.agentsModel]) {
    await expect(view.getByTestId(id)).toBeVisible();
    const box = await view.getByTestId(id).boundingBox();
    expect(box).not.toBeNull();
    expect(box!.x + box!.width).toBeLessThanOrEqual(390);
  }
  const name = await view.getByTestId(ids.agentsName).boundingBox();
  const endpoint = await view.getByTestId(ids.agentsEndpoint).boundingBox();
  // The endpoint sits on its own line under the name, and nothing in it is clipped.
  expect(endpoint!.y).toBeGreaterThanOrEqual(name!.y + name!.height);
  expect(
    await view.getByTestId(ids.agentsEndpoint).evaluate((e) => e.scrollWidth <= e.clientWidth),
  ).toBe(true);
  await expect(view.getByTestId(ids.agentsEndpoint)).toHaveText(
    'api.cursor.com · pool eu-build-west-2-large-gpu-runners',
  );
});
