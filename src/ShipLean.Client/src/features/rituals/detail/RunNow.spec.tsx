import { expect, test } from '@playwright/experimental-ct-react';
import type { Page } from 'playwright';
import { stubShell } from '../../../pages/screenshots/shellStub';
import { stubRituals, type RitualWrites } from '../ct/stubRituals';
import { ritualFixtures } from '../fixtures';
import { ritualsTestIds as ids } from '../testIds';
import { harnessIds } from './ct/harnessIds';
import { RitualPageBodyHarness } from './ct/RitualPageBodyHarness';

// Run now on one ritual (C4: POST .../run-now). Started opens the run; a refusal shows the server's own message by the button,
// opens nothing, and goes away when a later press works. The messages are the ones RitualRunNow sends.
const ritual = ritualFixtures.ritual;
const runNowUrl = `/api/projects/p1/rituals/${ritual.id}/run-now`;
const newRunId = '0193e000-0000-7000-8000-000000000999';

const refusal = (status: number, code: string, error: string) => ({
  status,
  json: { error, code },
});

const mount = async (page: Page, writes: RitualWrites = {}) => {
  await page.setViewportSize({ width: 1280, height: 900 });
  await stubShell(page);
  const { requests } = await stubRituals(page, { ritual }, writes);
  return {
    posts: () =>
      requests.filter((request) => request.method === 'POST' && request.url === runNowUrl),
  };
};

test('RunNow_WhenItStarts_ShouldOpenTheNewRunAndShowNoMessage', async ({
  mount: mountComponent,
  page,
}) => {
  const { posts } = await mount(page, { runNow: { status: 200, json: { runId: newRunId } } });
  await mountComponent(<RitualPageBodyHarness ritualId={ritual.id} />);

  await page.getByTestId(ids.runNow).click();

  await expect(page.getByTestId(harnessIds.changes)).toHaveText(JSON.stringify([newRunId]));
  await expect(page.getByTestId(harnessIds.runId)).toHaveText(newRunId);
  await expect(page.getByTestId(ids.runPanel)).toHaveAttribute('data-run-id', newRunId);
  await expect(page.getByTestId(ids.runNowError)).toHaveCount(0);
  expect(posts()).toHaveLength(1);
});

const refusals = [
  ['AlreadyRunning', 409, 'conflict', 'This ritual is already running.'],
  ['WaitingForAnswer', 409, 'conflict', 'This ritual is waiting for an answer.'],
  [
    'Blocked',
    422,
    'blocked',
    "This project has no agent connection. Choose one in the project's General settings.",
  ],
  [
    'TooSoon',
    429,
    'rate_limited',
    'This ritual was run a moment ago. Wait a minute and try again.',
  ],
] as const;

for (const [name, status, code, message] of refusals) {
  test(`RunNow_When${name}_ShouldShowTheServersMessageByTheButtonAndOpenNothing`, async ({
    mount: mountComponent,
    page,
  }) => {
    const { posts } = await mount(page, { runNow: refusal(status, code, message) });
    await mountComponent(<RitualPageBodyHarness ritualId={ritual.id} />);

    await page.getByTestId(ids.runNow).click();

    await expect(page.getByTestId(ids.runNowError)).toHaveText(message);
    await expect(page.getByTestId(ids.runNow)).toBeEnabled();
    await expect(page.getByTestId(harnessIds.changes)).toHaveText('[]');
    await expect(page.getByTestId(ids.runPanel)).toHaveCount(0);
    expect(posts()).toHaveLength(1);
    // A refusal reads the screen again, and the page it reads stays.
    await expect(page.getByTestId(ids.pageTitle)).toHaveText(ritual.name);
  });
}

test('RunNow_WhenARefusalIsFollowedByAPressThatWorks_ShouldRemoveTheMessage', async ({
  mount: mountComponent,
  page,
}) => {
  await mount(page);
  let answer: { status: number; json: unknown } = refusal(
    409,
    'conflict',
    'This ritual is already running.',
  );
  await page.route(runNowUrl, (route) => route.fulfill(answer));
  await mountComponent(<RitualPageBodyHarness ritualId={ritual.id} />);

  await page.getByTestId(ids.runNow).click();
  await expect(page.getByTestId(ids.runNowError)).toBeVisible();
  answer = { status: 200, json: { runId: newRunId } };
  await page.getByTestId(ids.runNow).click();

  await expect(page.getByTestId(harnessIds.runId)).toHaveText(newRunId);
  await expect(page.getByTestId(ids.runNowError)).toHaveCount(0);
});

test('RunNow_WhenPressedTwiceQuickly_ShouldSendOneRequestAndStayBusyUntilItAnswers', async ({
  mount: mountComponent,
  page,
}) => {
  await mount(page);
  let release!: () => void;
  const gate = new Promise<void>((resolve) => {
    release = resolve;
  });
  let sent = 0;
  await page.route(runNowUrl, async (route) => {
    sent += 1;
    await gate;
    await route.fulfill({ json: { runId: newRunId } });
  });
  await mountComponent(<RitualPageBodyHarness ritualId={ritual.id} />);
  const button = page.getByTestId(ids.runNow);
  await expect(button).toBeEnabled();

  // Both clicks happen in one task, before React can show the busy state.
  await button.evaluate((element) => {
    (element as HTMLButtonElement).click();
    (element as HTMLButtonElement).click();
  });
  await expect(button).toHaveAttribute('aria-busy', 'true');
  await expect(button).toBeDisabled();
  expect(sent).toBe(1);

  release();
  await expect(page.getByTestId(harnessIds.changes)).toHaveText(JSON.stringify([newRunId]));
  await expect(button).toBeEnabled();
  expect(sent).toBe(1);
});
