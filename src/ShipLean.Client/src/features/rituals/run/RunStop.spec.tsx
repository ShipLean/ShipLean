import { expect, test } from '@playwright/experimental-ct-react';
import type { Page } from 'playwright';
import { componentTestIds } from '../../../components/testIds';
import { ritualsTestIds as ids } from '../testIds';
import { runHarnessIds } from './ct/harnessIds';
import { RitualRunHarness } from './ct/RitualRunHarness';
import { runDetails, withSession } from './ct/runFixtures';
import { stubRun } from './ct/stubRun';

// Stop on a live run: it asks once in a dialog, sends one request, and shows "Stopping…" until the server says the run
// stopped, also after a reload (the session's stopRequested). The Stop in the dialog has the same test id, so it is found
// inside the dialog.
const route = { hooksConfig: { route: '/p/SHIP/rituals/r?run=1' } };
const stopButton = (page: Page) => page.getByTestId(ids.runPanel).getByTestId(ids.runStop);
const dialog = (page: Page) => page.getByTestId(componentTestIds.dialog);
const confirm = (page: Page) => dialog(page).getByTestId(ids.runStop);

for (const state of ['needsInput', 'working', 'starting'] as const) {
  test(`RunStop_When${state}_ShouldAskThenStopOnceAndShowStopping`, async ({ mount, page }) => {
    await page.setViewportSize({ width: 1280, height: 720 });
    const stub = await stubRun(page, runDetails[state]);
    const release = stub.hold('stop');
    await mount(<RitualRunHarness canManage />, route);

    await stopButton(page).click();
    await expect(dialog(page)).toBeVisible();
    expect(stub.calls('/stop')).toHaveLength(0);
    await confirm(page).dblclick();
    await expect.poll(() => stub.calls('/stop').length).toBe(1);
    await expect(dialog(page)).toHaveCount(0);
    // Asked, sent: shown as stopping before the server answers, and Stop can't go out again.
    await expect(page.getByTestId(ids.runPanel).getByTestId(ids.runStop)).toHaveCount(0);
    await expect(page.getByTestId(ids.runPanel)).toContainText('Stopping…');

    // The server took it; the session now says stopRequested.
    stub.setRun({
      ...runDetails[state],
      session: withSession(runDetails[state], { stopRequested: true }).session,
    });
    release();
    await expect.poll(() => stub.reads().length).toBe(2);
    await expect(page.getByTestId(ids.runPanel)).toContainText('Stopping…');
    expect(stub.calls('/stop')).toHaveLength(1);

    // The agent confirms: the run is canceled and nothing is stopping any more.
    stub.setRun(runDetails.canceled);
    await page.getByTestId(runHarnessIds.refetch).click();
    await expect(page.getByTestId(ids.runStateChip)).toHaveAttribute('data-state', 'canceled');
    await expect(page.getByTestId(ids.runPanel)).not.toContainText('Stopping…');
  });
}

test('RunStop_WhenTheQuestionIsCancelled_ShouldSendNothingAndKeepStop', async ({ mount, page }) => {
  await page.setViewportSize({ width: 1280, height: 720 });
  const stub = await stubRun(page, runDetails.working);
  await mount(<RitualRunHarness canManage />, route);

  await stopButton(page).click();
  await expect(dialog(page)).toBeVisible();
  await dialog(page).getByTestId(componentTestIds.dialogClose).click();
  await expect(dialog(page)).toHaveCount(0);
  await expect(stopButton(page)).toBeVisible();

  await stopButton(page).click();
  await page.keyboard.press('Escape');
  await expect(dialog(page)).toHaveCount(0);
  await expect(stopButton(page)).toBeVisible();
  expect(stub.calls('/stop')).toHaveLength(0);
});

test('RunStop_WhenTheSessionHasStopRequested_ShouldShowStoppingFromTheRead', async ({
  mount,
  page,
}) => {
  await page.setViewportSize({ width: 1280, height: 720 });
  await stubRun(page, withSession(runDetails.working, { stopRequested: true }));
  await mount(<RitualRunHarness canManage />, route);

  await expect(page.getByTestId(ids.runPanel)).toContainText('Stopping…');
  await expect(page.getByTestId(ids.runPanel).getByTestId(ids.runStop)).toHaveCount(0);
});

test('RunStop_WhenTheServerRefuses_ShouldShowItsMessageAndAllowStopAgain', async ({
  mount,
  page,
}) => {
  await page.setViewportSize({ width: 1280, height: 720 });
  const stub = await stubRun(page, runDetails.working);
  stub.control.stop = {
    status: 409,
    json: { code: 'conflict', error: 'The run is no longer live.' },
  };
  await mount(<RitualRunHarness canManage />, route);

  await stopButton(page).click();
  await confirm(page).click();

  await expect(page.getByTestId(ids.runActionError)).toContainText('The run is no longer live.');
  await expect(page.getByTestId(ids.runPanel)).not.toContainText('Stopping…');
  await expect(stopButton(page)).toBeVisible();
});

for (const state of ['completed', 'failed', 'skipped', 'canceled'] as const) {
  test(`RunStop_When${state}_ShouldHaveNoStop`, async ({ mount, page }) => {
    await page.setViewportSize({ width: 1280, height: 720 });
    await stubRun(page, runDetails[state]);
    await mount(<RitualRunHarness canManage />, route);

    await expect(page.getByTestId(ids.runPanel)).toBeVisible();
    await expect(page.getByTestId(ids.runStop)).toHaveCount(0);
  });
}

test('RunStop_WhenAMemberOpensALiveRun_ShouldHaveNoStop', async ({ mount, page }) => {
  await page.setViewportSize({ width: 1280, height: 720 });
  await stubRun(page, runDetails.working);
  await mount(<RitualRunHarness canManage={false} />, route);

  await expect(page.getByTestId(ids.runPanel)).toBeVisible();
  await expect(page.getByTestId(ids.runStop)).toHaveCount(0);
});
