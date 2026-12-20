import { expect, test } from '@playwright/experimental-ct-react';
import { SessionEnd } from './SessionEnd';
import { atCapacityPanel, capacityEnd, capacityPanel, poolName } from './ct/capacityFixtures';
import { mountPanel, stubPanel } from './ct/capacityStubs';
import { endedSession } from './ct/fixtures';
import { agentPanelTestIds as ids } from './testIds';

test('SessionEnd_WhenTheEndIsCapacity_ShouldShowTheReasonAndRetry', async ({ mount, page }) => {
  await stubPanel(page, capacityPanel);
  const screen = await mountPanel(mount, page);

  const end = screen.getByTestId(ids.sessionEnd);
  await expect(end).toHaveAttribute('data-reason', 'capacity');
  await expect(end).toContainText(capacityEnd.endText!);
  await expect(screen.getByTestId(ids.retry)).toHaveText('Retry');
  await expect(screen.getByTestId(ids.retryNote)).toHaveText(
    `Starts a new session on ${poolName}. ShipLean doesn’t retry by itself.`,
  );
});

test('SessionEnd_WhenRetryIsPressed_ShouldStartASessionAndShowItSubmitted', async ({
  mount,
  page,
}) => {
  const { starts } = await stubPanel(page, capacityPanel);
  const screen = await mountPanel(mount, page);

  await screen.getByTestId(ids.retry).click();

  await expect(screen.getByTestId(ids.state).first()).toHaveAttribute('data-state', 'submitted');
  expect(starts).toHaveLength(1);
  await expect(screen.getByTestId(ids.retry)).toHaveCount(0);
});

test('SessionEnd_WhenRetryIsRefused_ShouldShowTheStartError', async ({ mount, page }) => {
  const refusal =
    'The agent platform still has no room: pool eu-build has no free workers (8 of 8 busy). Try again when a session ends.';
  await stubPanel(page, capacityPanel, refusal);
  const screen = await mountPanel(mount, page);

  await screen.getByTestId(ids.retry).click();

  await expect(screen.getByTestId(ids.actionError)).toHaveText(refusal);
  await expect(screen.getByTestId(ids.retry)).toBeEnabled();
});

test('SessionEnd_WhenTheStartIsAtCapacity_ShouldShowItsMessageAndNoStart', async ({
  mount,
  page,
}) => {
  await stubPanel(page, atCapacityPanel);
  const screen = await mountPanel(mount, page);

  await expect(screen.getByTestId(ids.startBlocked)).toHaveText(
    atCapacityPanel.availability.message,
  );
  await expect(screen.getByTestId(ids.start)).toHaveCount(0);
});

test('SessionEnd_WhenTheEndIsNotCapacity_ShouldOfferNoRetry', async ({ mount, page }) => {
  const other = endedSession('s-other', {
    state: 'failed',
    endReason: 'agentError',
    endText: 'The agent reported an error: x',
  });
  await mount(<SessionEnd session={other} retry={{ pending: false, onRetry: () => undefined }} />);

  await expect(page.getByTestId(ids.retry)).toHaveCount(0);
});
