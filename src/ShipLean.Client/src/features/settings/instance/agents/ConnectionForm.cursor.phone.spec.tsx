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
    const box = await view.getByTestId(id).boundingBox();
    expect((box?.x ?? 0) + (box?.width ?? 0)).toBeLessThanOrEqual(390);
  }
});
