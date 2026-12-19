import { expect, test } from '@playwright/experimental-ct-react';
import { AppRoutes } from '../../../AppRoutes';
import { designReviewTestIds as ids } from '../testIds';
import { stubAgent } from './agentHarness';
import { reviewRoute, reviewStates } from './stubReview';

test('AgentSheet_OnAPhone_ShouldSend', async ({ mount, page }) => {
  const { sent } = await stubAgent(page, 'send');
  await mount(<AppRoutes />, { hooksConfig: { route: reviewRoute() } });
  await page.getByTestId(ids.mobileAgent).click();
  await expect(page.getByTestId(ids.sheetTitle)).toHaveText('Agent');
  expect(Math.round((await page.getByTestId(ids.agentMessage).boundingBox())!.height)).toBe(80);
  await page.getByTestId(ids.agentMessage).fill('Keep the pictures at this size.');
  await page.getByTestId(ids.agentSend).click();
  await expect.poll(() => sent.length).toBe(1);
  expect(sent[0]).toMatchObject({ items: ['a1', 'c1', 'c2', 'c3'] });
});

test('AgentSheet_OnAPhone_WhenEnding_ShouldConfirmInlineInTheSheet', async ({ mount, page }) => {
  const read = reviewStates.send();
  const waiting = { ...read, agent: { ...read.agent!, state: 'waiting' as const } };
  const { calls } = await stubAgent(page, 'send', { review: waiting });
  await mount(<AppRoutes />, { hooksConfig: { route: reviewRoute() } });
  await page.getByTestId(ids.mobileAgent).click();
  await page.getByTestId(ids.agentEnd).click();
  await expect(page.getByTestId(ids.sheet)).toContainText('End this session?');
  expect(calls.writes.some((path) => path.endsWith('/session/end'))).toBe(false);
  await page.getByTestId(ids.agentEnd).click();
  await expect.poll(() => calls.writes.some((path) => path.endsWith('/session/end'))).toBe(true);
  await expect(page.getByTestId(ids.sheet)).toContainText(
    'Session ended. The next batch starts a new one.',
  );
});
