import { expect, test } from '@playwright/experimental-ct-react';
import type { Page } from 'playwright';
import type { RitualRunState } from '@shiplean/core/api/rituals';
import { agentPanelTestIds as agent } from '../../agentPanel/testIds';
import { ritualsTestIds as ids } from '../testIds';
import { runHarnessIds } from './ct/harnessIds';
import { RitualRunHarness } from './ct/RitualRunHarness';
import { QUESTION, activity, runDetails, withActivities, withSession } from './ct/runFixtures';
import { stubRun } from './ct/stubRun';

// One run opened in its row (design/screens/ritual.light.png) or its card, at 1280 px, in light and dark. The reply box is
// RunReply.spec.tsx, Stop is RunStop.spec.tsx, the phone is RitualRunPanel.phone.spec.tsx.
const route = { hooksConfig: { route: '/p/SHIP/rituals/r?run=1' } };
const panel = (page: Page) => page.getByTestId(ids.runPanel);

const states: RitualRunState[] = [
  'starting',
  'working',
  'needsInput',
  'completed',
  'failed',
  'stale',
  'canceled',
  'skipped',
  'blocked',
];

for (const state of states) {
  test(`RitualRunPanel_When${state}_ShouldShowItsStateAndWhatItSays`, async ({ mount, page }) => {
    await page.setViewportSize({ width: 1280, height: 720 });
    const detail = runDetails[state];
    await stubRun(page, detail);
    await mount(<RitualRunHarness canManage />, route);

    await expect(panel(page)).toBeVisible();
    await expect(panel(page).getByTestId(ids.runStateChip)).toHaveAttribute('data-state', state);
    if (detail.session === null) {
      // Skipped and blocked: no session, so no connection or activity; the reason and when it was due.
      await expect(panel(page).getByTestId(ids.runText)).toHaveText(detail.run.text);
      await expect(panel(page).getByTestId(ids.runDue)).toContainText(detail.run.dueLabel);
      await expect(panel(page).getByTestId(agent.connection)).toHaveCount(0);
      await expect(panel(page).getByTestId(ids.runStop)).toHaveCount(0);
    } else {
      await expect(panel(page).getByTestId(agent.connection)).toHaveText(
        detail.session.connectionName,
      );
      await expect(panel(page)).toContainText(`Started ${detail.session.startedLabel}`);
      if (state === 'needsInput') {
        // A run that waits says since when and not as whom, as the mock-up does (RunSessionLine.spec.tsx has the words).
        await expect(panel(page)).toContainText(
          `waiting since ${detail.session.lastActivityLabel}`,
        );
        await expect(panel(page).getByTestId(ids.runSession)).not.toContainText(detail.actsAsName);
      } else {
        await expect(panel(page)).toContainText(detail.actsAsName);
      }
      if (detail.session.endedLabel !== null) {
        await expect(panel(page)).toContainText(`ended ${detail.session.endedLabel}`);
      }
    }
    if (state === 'completed') {
      // The closing message says it; "Why it ended: The agent finished." would say it twice.
      await expect(panel(page).getByTestId(agent.sessionEnd)).toHaveCount(0);
      await expect(panel(page).getByTestId(ids.runClosing)).toContainText('Nothing is behind.');
    } else {
      await expect(panel(page).getByTestId(ids.runClosing)).toHaveCount(0);
    }
    if (state === 'needsInput') {
      await expect(panel(page).getByTestId(ids.runQuestion)).toContainText(QUESTION);
      await expect(panel(page)).toContainText(
        `New runs are skipped while this one waits. Next due: ${detail.nextDueLabel}.`,
      );
    } else {
      await expect(panel(page).getByTestId(ids.runQuestion)).toHaveCount(0);
    }
    if (state === 'failed' || state === 'stale' || state === 'canceled') {
      await expect(panel(page).getByTestId(agent.sessionEnd)).toContainText(
        detail.session?.endText ?? '',
      );
    }
  });
}

for (const scheme of ['light', 'dark'] as const) {
  test(`RitualRunPanel_WhenCompleted_ShouldFitTheViewportWithoutScrollingSideways_${scheme}`, async ({
    mount,
    page,
  }) => {
    await page.setViewportSize({ width: 1280, height: 720 });
    await page.emulateMedia({ colorScheme: scheme });
    await stubRun(
      page,
      withSession(runDetails.completed, {
        urls: [{ label: 'Pull request #482', url: 'https://example.test/pull/482' }],
      }),
    );
    await mount(<RitualRunHarness canManage />, route);

    const link = panel(page).getByTestId(agent.link);
    await expect(link).toHaveText('Pull request #482');
    await expect(link).toHaveAttribute('target', '_blank');
    const sizes = await page.evaluate(() => ({
      scroll: document.documentElement.scrollWidth,
      client: document.documentElement.clientWidth,
    }));
    expect(sizes.scroll).toBeLessThanOrEqual(sizes.client);
  });
}

test('RitualRunPanel_WhenLoading_ShouldShowLoadingUntilTheRunArrives', async ({ mount, page }) => {
  let release: () => void = () => undefined;
  const gate = new Promise<void>((resolve) => {
    release = resolve;
  });
  await page.route(/\/runs\/[^/?]+$/, async (request) => {
    await gate;
    await request.fulfill({ json: runDetails.working });
  });
  await mount(<RitualRunHarness canManage />, route);

  await expect(page.getByTestId(ids.runLoading)).toBeVisible();
  await expect(page.getByTestId(ids.runPanel)).toHaveCount(0);
  release();
  await expect(panel(page)).toBeVisible();
  await expect(page.getByTestId(ids.runLoading)).toHaveCount(0);
});

test('RitualRunPanel_WhenTheReadFails_ShouldShowTheErrorWithRetryAndRetryReadsAgain', async ({
  mount,
  page,
}) => {
  const stub = await stubRun(page, {
    status: 500,
    json: { code: 'internal_error', error: 'Something went wrong.' },
  });
  await mount(<RitualRunHarness canManage />, route);

  await expect(page.getByTestId(ids.runError)).toContainText('Something went wrong.');
  stub.setRun(runDetails.working);
  await page.getByTestId(ids.runRetry).click();
  await expect(panel(page)).toBeVisible();
  await expect(page.getByTestId(ids.runError)).toHaveCount(0);
});

test('RitualRunPanel_WhenTheRunDoesNotExist_ShouldSaySoPlainlyWithoutRetry', async ({
  mount,
  page,
}) => {
  await stubRun(page, {
    status: 404,
    json: { code: 'not_found', error: 'Run not found.' },
  });
  await mount(<RitualRunHarness canManage />, route);

  await expect(page.getByTestId(ids.runError)).toContainText("This run doesn't exist.");
  await expect(page.getByTestId(ids.runRetry)).toHaveCount(0);
});

test('RitualRunPanel_WhenARefetchFailsAfterTheRunLoaded_ShouldKeepShowingTheRun', async ({
  mount,
  page,
}) => {
  const stub = await stubRun(page, runDetails.working);
  await mount(<RitualRunHarness canManage />, route);
  await expect(panel(page)).toBeVisible();

  stub.control.read = {
    status: 500,
    json: { code: 'internal_error', error: 'Something went wrong.' },
  };
  await page.getByTestId(runHarnessIds.refetch).click();
  await expect.poll(() => stub.reads().length).toBe(2);
  await expect(panel(page)).toBeVisible();
  await expect(page.getByTestId(ids.runError)).toHaveCount(0);
});

test('RitualRunPanel_When200Activities_ShouldListThemAllAndStayInsideItsBox', async ({
  mount,
  page,
}) => {
  await page.setViewportSize({ width: 1280, height: 720 });
  const many = Array.from({ length: 200 }, (_, index) => activity(index + 1, `Step ${index + 1}`));
  await stubRun(page, withActivities(runDetails.working, many));
  await mount(<RitualRunHarness canManage height={400} />, route);

  await expect(panel(page).getByTestId(agent.activity)).toHaveCount(200);
  const box = (await page.getByTestId(runHarnessIds.scroller).boundingBox())!;
  expect(box.height).toBeLessThanOrEqual(400);
});

test('RitualRunPanel_WhenARefetchBringsNewActivities_ShouldKeepTheScrollPosition', async ({
  mount,
  page,
}) => {
  await page.setViewportSize({ width: 1280, height: 720 });
  const many = Array.from({ length: 200 }, (_, index) => activity(index + 1, `Step ${index + 1}`));
  const stub = await stubRun(page, withActivities(runDetails.working, many));
  await mount(<RitualRunHarness canManage height={400} />, route);
  await expect(panel(page).getByTestId(agent.activity)).toHaveCount(200);
  const scroller = page.getByTestId(runHarnessIds.scroller);
  await scroller.evaluate((element) => {
    element.scrollTop = 1500;
  });
  const before = await scroller.evaluate((element) => element.scrollTop);
  expect(before).toBeGreaterThan(1000);

  stub.setRun(withActivities(runDetails.working, [...many, activity(201, 'Step 201')]));
  await page.getByTestId(runHarnessIds.refetch).click();
  await expect(panel(page).getByTestId(agent.activity)).toHaveCount(201);
  expect(await scroller.evaluate((element) => element.scrollTop)).toBe(before);
});

test('RitualRunPanel_WhenALineHasNoBreaksAt390px_ShouldWrapItInsideThePanel', async ({
  mount,
  page,
}) => {
  await page.setViewportSize({ width: 390, height: 844 });
  const unbroken = 'x'.repeat(400);
  await stubRun(
    page,
    withSession(
      { ...runDetails.completed, closingMessage: unbroken },
      { activities: [activity(1, unbroken)] },
    ),
  );
  await mount(<RitualRunHarness canManage />, route);

  await expect(panel(page).getByTestId(ids.runClosing)).toContainText(unbroken);
  const sizes = await page.evaluate(() => ({
    scroll: document.documentElement.scrollWidth,
    client: document.documentElement.clientWidth,
  }));
  expect(sizes.scroll).toBeLessThanOrEqual(sizes.client);
  const box = (await panel(page).boundingBox())!;
  expect(box.x + box.width).toBeLessThanOrEqual(390);
});

test('RitualRunPanel_WhenTheClosingMessageHasHtml_ShouldShowItAsText', async ({ mount, page }) => {
  const html = 'Done <b>bold</b> <img src=x onerror="window.pwned=1">\nsecond line';
  await stubRun(page, { ...runDetails.completed, closingMessage: html });
  await mount(<RitualRunHarness canManage />, route);

  const closing = panel(page).getByTestId(ids.runClosing);
  await expect(closing).toContainText('<b>bold</b>');
  await expect(closing.locator('b, img')).toHaveCount(0);
  expect(await page.evaluate(() => 'pwned' in window)).toBe(false);
  // The line break is kept.
  expect(await closing.evaluate((element) => (element as HTMLElement).innerText)).toContain(
    '\nsecond line',
  );
});

test('RitualRunPanel_WhenAnActivityOfTheQuestionIsInTheLog_ShouldShowTheQuestionOnce', async ({
  mount,
  page,
}) => {
  await stubRun(page, runDetails.needsInput);
  await mount(<RitualRunHarness canManage />, route);

  await expect(panel(page).getByText(QUESTION)).toHaveCount(1);
  await expect(panel(page).getByTestId(agent.elicitationHint)).toHaveCount(0);
});

test('RitualRunPanel_WhenAnEarlierQuestionWasAnswered_ShouldNotTellToReplyInAComment', async ({
  mount,
  page,
}) => {
  await stubRun(
    page,
    withActivities(runDetails.working, [
      activity(1, 'Which branch?', { type: 'elicitation' }),
      activity(2, 'main', { type: 'prompt' }),
    ]),
  );
  await mount(<RitualRunHarness canManage />, route);

  await expect(panel(page).getByTestId(agent.elicitation)).toContainText('Which branch?');
  await expect(panel(page).getByTestId(agent.elicitationHint)).toHaveCount(0);
});

// The closing message is shown in its box, so the thought and response that say the same words end the list are not listed too.
const closingT = 'Nothing is behind.';
const completedWith = (activities: ReturnType<typeof activity>[]) =>
  withActivities(runDetails.completed, activities);

test('RitualRunPanel_WhenTheLogEndsWithAThoughtAndAResponseThatAreTheClosingMessage_ShouldShowItOnceInTheBox', async ({
  mount,
  page,
}) => {
  await stubRun(
    page,
    completedWith([
      activity(1, 'Listed 214 packages', { type: 'action', action: 'List packages' }),
      activity(2, closingT, { type: 'thought' }),
      activity(3, closingT, { type: 'response' }),
    ]),
  );
  await mount(<RitualRunHarness canManage />, route);

  await expect(panel(page).getByTestId(ids.runClosing)).toContainText(closingT);
  await expect(panel(page).getByText(closingT)).toHaveCount(1);
  await expect(panel(page).getByTestId(agent.activity)).toHaveCount(1);
  await expect(panel(page).getByTestId(agent.activity)).toContainText('List packages');
});

test('RitualRunPanel_WhenAnEarlierThoughtSaysTheClosingMessage_ShouldKeepIt', async ({
  mount,
  page,
}) => {
  await stubRun(
    page,
    completedWith([
      activity(1, closingT, { type: 'thought' }),
      activity(2, 'Listed 214 packages', { type: 'action', action: 'List packages' }),
      activity(3, closingT, { type: 'thought' }),
      activity(4, closingT, { type: 'response' }),
    ]),
  );
  await mount(<RitualRunHarness canManage />, route);

  await expect(panel(page).getByTestId(agent.activity)).toHaveCount(2);
  await expect(panel(page).getByTestId(agent.activities).getByText(closingT)).toHaveCount(1);
  await expect(panel(page).getByText(closingT)).toHaveCount(2);
});

test('RitualRunPanel_WhenTheClosingMessageWasTheWholeLog_ShouldNotSayNoActivityYet', async ({
  mount,
  page,
}) => {
  await stubRun(
    page,
    completedWith([
      activity(1, closingT, { type: 'thought' }),
      activity(2, closingT, { type: 'response' }),
    ]),
  );
  await mount(<RitualRunHarness canManage />, route);

  await expect(panel(page).getByTestId(ids.runClosing)).toContainText(closingT);
  await expect(panel(page).getByTestId(agent.activity)).toHaveCount(0);
  await expect(panel(page).getByTestId(agent.empty)).toHaveCount(0);
});

test('RitualRunPanel_WhenAStoppedRunEndsWithAResponse_ShouldListIt', async ({ mount, page }) => {
  await stubRun(
    page,
    withActivities(runDetails.canceled, [activity(1, 'Stopped on request.', { type: 'response' })]),
  );
  await mount(<RitualRunHarness canManage />, route);

  await expect(panel(page).getByTestId(ids.runClosing)).toHaveCount(0);
  await expect(panel(page).getByTestId(agent.activity)).toContainText('Stopped on request.');
});
