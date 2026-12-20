import { expect, test } from '@playwright/experimental-ct-react';
import { SessionEnd } from './SessionEnd';
import {
  atCapacity,
  atCapacityPanel,
  capacityEnd,
  capacityPanel,
  poolName,
} from './ct/capacityFixtures';
import { liveSessionMessage, mountPanel, stubPanel } from './ct/capacityStubs';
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

test('SessionEnd_WhenRetryIsRefusedAtCapacity_ShouldShowTheStartError', async ({ mount, page }) => {
  // The limit filled up between the panel read and the click: Start answers 400 with C3's fixed message.
  await stubPanel(page, capacityPanel, {
    status: 400,
    code: 'validation',
    error: atCapacity.message,
  });
  const screen = await mountPanel(mount, page);

  await screen.getByTestId(ids.retry).click();

  await expect(screen.getByTestId(ids.actionError)).toHaveText(atCapacity.message);
  await expect(screen.getByTestId(ids.retry)).toBeEnabled();
});

test('SessionEnd_WhenRetryFindsALiveSession_ShouldShowTheStartError', async ({ mount, page }) => {
  await stubPanel(page, capacityPanel, {
    status: 409,
    code: 'conflict',
    error: liveSessionMessage,
  });
  const screen = await mountPanel(mount, page);

  await screen.getByTestId(ids.retry).click();

  await expect(screen.getByTestId(ids.actionError)).toHaveText(liveSessionMessage);
});

test('SessionEnd_WhenTheRetriedSessionEndsCapacityAgain_ShouldShowItWithRetryAndFoldTheFirst', async ({
  mount,
  page,
}) => {
  const { starts } = await stubPanel(page, capacityPanel, 'endsCapacity');
  const screen = await mountPanel(mount, page);

  await screen.getByTestId(ids.retry).click();

  await expect(screen.getByTestId(ids.earlierSession)).toHaveCount(1);
  await expect(screen.getByTestId(ids.sessionEnd).first()).toContainText(capacityEnd.endText!);
  await expect(screen.getByTestId(ids.sessionEnd).last()).toBeHidden();
  await expect(screen.getByTestId(ids.retry)).toBeVisible();
  await expect(screen.getByTestId(ids.actionError)).toHaveCount(0);
  expect(starts).toHaveLength(1);
});

test('SessionEnd_WhenTheStartIsBlocked_ShouldHideRetryOnACapacityEnd', async ({ mount, page }) => {
  await stubPanel(page, { ...capacityPanel, availability: atCapacity });
  const screen = await mountPanel(mount, page);

  await expect(screen.getByTestId(ids.sessionEnd)).toContainText(capacityEnd.endText!);
  await expect(screen.getByTestId(ids.retry)).toHaveCount(0);
});

test('SessionEnd_WhenACapacityEndIsAnEarlierSession_ShouldOfferNoRetry', async ({
  mount,
  page,
}) => {
  const current = endedSession('s-current', {
    state: 'completed',
    endReason: 'completed',
    endText: 'The agent finished.',
  });
  await stubPanel(page, { ...capacityPanel, sessions: [current, capacityEnd] });
  const screen = await mountPanel(mount, page);

  await screen.getByTestId(ids.earlierSession).locator('summary').click();

  await expect(screen.getByTestId(ids.sessionEnd)).toHaveCount(2);
  await expect(screen.getByTestId(ids.retry)).toHaveCount(0);
});

test('SessionEnd_WhenARunIsCanceledInCursor_ShouldShowItsDetailAndNoRetry', async ({
  mount,
  page,
}) => {
  const canceled = endedSession('s-canceled', {
    state: 'failed',
    endReason: 'canceled',
    endText: 'The agent session was stopped.',
    endDetail: 'Cursor cancelled the run.',
  });
  await stubPanel(page, { ...capacityPanel, sessions: [canceled] });
  const screen = await mountPanel(mount, page);

  const end = screen.getByTestId(ids.sessionEnd);
  await expect(end).toContainText('The agent session was stopped.');
  await expect(end).toContainText('Cursor cancelled the run.');
  await expect(screen.getByTestId(ids.retry)).toHaveCount(0);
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
