import { expect, test } from '@playwright/experimental-ct-react';
import type { Page } from 'playwright';
import { ritualsTestIds as ids } from '../testIds';
import { runHarnessIds } from './ct/harnessIds';
import { RitualRunHarness } from './ct/RitualRunHarness';
import {
  QUESTION,
  answerPrompt,
  elicitation,
  runDetails,
  waitingWith,
  withActivities,
} from './ct/runFixtures';
import { stubRun } from './ct/stubRun';

// The reply box of a run that waits for an answer (design/screens/ritual-run-question.light.png): who has it, what Send does
// and what stays in the box. Answers are held and released by the spec, so their order is the spec's.
const route = { hooksConfig: { route: '/p/SHIP/rituals/r?run=1' } };
const box = (page: Page) => page.getByTestId(ids.runReplyText);
const send = (page: Page) => page.getByTestId(ids.runReplySend);

test('RunReply_WhenTheBoxIsEmpty_ShouldKeepSendOff', async ({ mount, page }) => {
  await page.setViewportSize({ width: 1280, height: 720 });
  await stubRun(page, runDetails.needsInput);
  await mount(<RitualRunHarness canManage />, route);

  await expect(box(page)).toHaveAttribute('placeholder', 'Reply to the agent');
  await expect(send(page)).toBeDisabled();
  await box(page).fill('   ');
  await expect(send(page)).toBeDisabled();
  await box(page).fill('3.2 is out');
  await expect(send(page)).toBeEnabled();
});

test('RunReply_WhenSent_ShouldPostTheTextOnceAndNotAllowTheSameAnswerAgainWhileTheRunStillWaits', async ({
  mount,
  page,
}) => {
  await page.setViewportSize({ width: 1280, height: 720 });
  const stub = await stubRun(page, runDetails.needsInput);
  const release = stub.hold('reply');
  await mount(<RitualRunHarness canManage />, route);

  await box(page).fill('3.2 is out');
  await send(page).dblclick();
  // While the request is out, the box and Send are off.
  await expect(send(page)).toBeDisabled();
  await expect(box(page)).toBeDisabled();
  await expect.poll(() => stub.calls('/reply').length).toBe(1);
  expect(stub.calls('/reply')[0].body).toEqual({ text: '3.2 is out' });

  // The server took it but the run still shows Needs input: the answer can't go out a second time.
  release();
  await expect.poll(() => stub.reads().length).toBe(2);
  await expect(box(page)).toBeDisabled();
  await expect(send(page)).toBeDisabled();
  expect(stub.calls('/reply')).toHaveLength(1);

  // The state moves on: the box goes.
  stub.setRun(runDetails.working);
  await page.getByTestId(runHarnessIds.refetch).click();
  await expect(box(page)).toHaveCount(0);
  await expect(page.getByTestId(ids.runQuestion)).toHaveCount(0);
});

test('RunReply_WhenTheServerRefuses_ShouldShowItsMessageAndKeepTheText', async ({
  mount,
  page,
}) => {
  await page.setViewportSize({ width: 1280, height: 720 });
  const stub = await stubRun(page, runDetails.needsInput);
  stub.control.reply = {
    status: 400,
    json: { code: 'validation', error: 'The answer is too long.' },
  };
  await mount(<RitualRunHarness canManage />, route);

  await box(page).fill('a long answer');
  await send(page).click();

  await expect(page.getByTestId(ids.runActionError)).toContainText('The answer is too long.');
  await expect(box(page)).toHaveValue('a long answer');
  await expect(box(page)).toBeEnabled();
  await expect(send(page)).toBeEnabled();
});

test('RunReply_WhenSomeoneAnsweredFirst_ShouldShowTheServersMessageReloadTheRunAndKeepTheText', async ({
  mount,
  page,
}) => {
  await page.setViewportSize({ width: 1280, height: 720 });
  const stub = await stubRun(page, runDetails.needsInput);
  stub.control.reply = {
    status: 409,
    json: { code: 'conflict', error: 'Someone answered this run first.' },
  };
  await mount(<RitualRunHarness canManage />, route);
  await expect.poll(() => stub.reads().length).toBe(1);

  await box(page).fill('my answer');
  // By the time the refusal arrives the run is working; the run is read again and the text is not lost.
  stub.setRun(withActivities(runDetails.working, [first, answer]));
  await send(page).click();

  await expect(page.getByTestId(ids.runActionError)).toContainText(
    'Someone answered this run first.',
  );
  // The box is gone with the question, and what was typed is still on the screen.
  await expect(page.getByTestId(ids.runActionError)).toContainText('my answer');
  await expect.poll(() => stub.reads().length).toBe(2);
  await expect(page.getByTestId(ids.runStateChip)).toHaveAttribute('data-state', 'working');
});

test('RunReply_WhenARefetchArrivesWhileTyping_ShouldKeepTheTextAndTheFocus', async ({
  mount,
  page,
}) => {
  await page.setViewportSize({ width: 1280, height: 720 });
  const stub = await stubRun(page, runDetails.needsInput);
  await mount(<RitualRunHarness canManage />, route);

  await box(page).click();
  await box(page).pressSequentially('half an ans');
  await expect.poll(() => stub.reads().length).toBe(1);
  // The run changes under the person (a new activity) and is read again.
  stub.setRun({
    ...runDetails.needsInput,
    nextDueLabel: 'Sun 3 Jan 06:00',
  });
  await page.evaluate(
    (testId) => document.querySelector<HTMLElement>(`[data-testid="${testId}"]`)?.click(),
    runHarnessIds.refetch,
  );
  await expect.poll(() => stub.reads().length).toBe(2);
  await expect(page.getByTestId(ids.runPanel)).toContainText('Next due: Sun 3 Jan 06:00.');

  await expect(box(page)).toHaveValue('half an ans');
  await expect(box(page)).toBeFocused();
  await box(page).pressSequentially('wer');
  await expect(box(page)).toHaveValue('half an answer');
});

test('RunReply_WhenAMember_ShouldSeeTheQuestionWithoutTheBox', async ({ mount, page }) => {
  await page.setViewportSize({ width: 1280, height: 720 });
  await stubRun(page, runDetails.needsInput);
  await mount(<RitualRunHarness canManage={false} />, route);

  await expect(page.getByTestId(ids.runQuestion)).toBeVisible();
  await expect(page.getByTestId(ids.runPanel)).toContainText(
    'New runs are skipped while this one waits.',
  );
  await expect(box(page)).toHaveCount(0);
  await expect(send(page)).toHaveCount(0);
  await expect(page.getByTestId(ids.runStop)).toHaveCount(0);
});

for (const scheme of ['light', 'dark'] as const) {
  test(`RunReply_WhenAnAdminSeesTheQuestion_ShouldPutBoxSendAndStopOnOneRow_${scheme}`, async ({
    mount,
    page,
  }) => {
    await page.setViewportSize({ width: 1280, height: 720 });
    await page.emulateMedia({ colorScheme: scheme });
    await stubRun(page, runDetails.needsInput);
    await mount(<RitualRunHarness canManage />, route);

    const text = (await box(page).boundingBox())!;
    const sendBox = (await send(page).boundingBox())!;
    const stop = (await page.getByTestId(ids.runStop).boundingBox())!;
    expect(Math.abs(text.y + text.height / 2 - (sendBox.y + sendBox.height / 2))).toBeLessThan(4);
    expect(Math.abs(stop.y + stop.height / 2 - (sendBox.y + sendBox.height / 2))).toBeLessThan(4);
    expect(text.x + text.width).toBeLessThan(sendBox.x);
    expect(sendBox.x + sendBox.width).toBeLessThan(stop.x);
  });
}

// What the server does with an answer: it adds a prompt activity (no signal) after the question and leaves the run in Needs
// input until the agent acts. So whether a question is answered is read from the activity log.
const first = elicitation(1, QUESTION);
const answer = answerPrompt(2, 'yes, 3.2 is out');

test('RunReply_WhenTheNextQuestionComesBeforeAnyOtherStateWasRead_ShouldGiveAnEmptyBoxThatIsOn', async ({
  mount,
  page,
}) => {
  await page.setViewportSize({ width: 1280, height: 720 });
  const stub = await stubRun(page, waitingWith([first]));
  await mount(<RitualRunHarness canManage />, route);

  await box(page).fill('yes, 3.2 is out');
  await send(page).click();
  await expect.poll(() => stub.reads().length).toBe(2);
  expect(stub.calls('/reply')).toHaveLength(1);

  // The agent asks again and the run never showed another state.
  stub.setRun(waitingWith([first, answer, elicitation(3, 'Which branch?')], 'Which branch?'));
  await page.getByTestId(runHarnessIds.refetch).click();
  await expect(page.getByTestId(ids.runQuestion)).toContainText('Which branch?');
  await expect(box(page)).toBeEnabled();
  await expect(box(page)).toHaveValue('');
  await box(page).fill('main');
  await send(page).click();
  await expect.poll(() => stub.calls('/reply').length).toBe(2);
  expect(stub.calls('/reply')[1].body).toEqual({ text: 'main' });
});

test('RunReply_WhenTheNextQuestionHasTheSameText_ShouldStillGiveAnEmptyBoxThatIsOn', async ({
  mount,
  page,
}) => {
  await page.setViewportSize({ width: 1280, height: 720 });
  const stub = await stubRun(page, waitingWith([first]));
  await mount(<RitualRunHarness canManage />, route);

  await box(page).fill('yes, 3.2 is out');
  await send(page).click();
  await expect.poll(() => stub.reads().length).toBe(2);

  stub.setRun(waitingWith([first, answer, elicitation(3, QUESTION)]));
  await page.getByTestId(runHarnessIds.refetch).click();
  await expect(box(page)).toBeEnabled();
  await expect(box(page)).toHaveValue('');
  await box(page).fill('no, still 3.1');
  await send(page).click();
  await expect.poll(() => stub.calls('/reply').length).toBe(2);
});

test('RunReply_WhenTheRunIsOpenedWithTheQuestionAlreadyAnswered_ShouldShowNoBoxAndTheAnswerOnce', async ({
  mount,
  page,
}) => {
  await page.setViewportSize({ width: 1280, height: 720 });
  await stubRun(page, waitingWith([first, answer]));
  await mount(<RitualRunHarness canManage />, route);

  const panel = page.getByTestId(ids.runPanel);
  await expect(page.getByTestId(ids.runAnswered)).toHaveText(
    "Answer sent. The agent hasn't picked it up yet.",
  );
  await expect(box(page)).toHaveCount(0);
  await expect(send(page)).toHaveCount(0);
  await expect(page.getByTestId(ids.runQuestion)).toHaveCount(0);
  // The question and the answer are in the list, each once; Stop and the line about skipped runs stay.
  await expect(panel.getByText(QUESTION)).toHaveCount(1);
  await expect(panel.getByText('yes, 3.2 is out')).toHaveCount(1);
  await expect(panel).toContainText('New runs are skipped while this one waits.');
  await expect(page.getByTestId(ids.runStop)).toBeVisible();
});

test('RunReply_WhenSomeoneElseAnswersWhileTextIsInTheBox_ShouldRemoveTheBoxKeepTheTextAndSendNothing', async ({
  mount,
  page,
}) => {
  await page.setViewportSize({ width: 1280, height: 720 });
  const stub = await stubRun(page, waitingWith([first]));
  await mount(<RitualRunHarness canManage />, route);

  await box(page).fill('my answer');
  stub.setRun(waitingWith([first, answer]));
  await page.getByTestId(runHarnessIds.refetch).click();

  await expect(page.getByTestId(ids.runAnswered)).toBeVisible();
  await expect(box(page)).toHaveCount(0);
  await expect(send(page)).toHaveCount(0);
  await expect(page.getByTestId(ids.runPanel)).toContainText('Your reply: my answer');
  expect(stub.calls('/reply')).toHaveLength(0);
});

test('RunReply_WhenAStopPromptFollowsTheQuestion_ShouldNotCountAsAnAnswer', async ({
  mount,
  page,
}) => {
  await page.setViewportSize({ width: 1280, height: 720 });
  await stubRun(page, waitingWith([first, answerPrompt(2, '', 'stop')]));
  await mount(<RitualRunHarness canManage />, route);

  await expect(page.getByTestId(ids.runQuestion)).toBeVisible();
  await expect(box(page)).toBeEnabled();
  await expect(page.getByTestId(ids.runAnswered)).toHaveCount(0);
});

test('RunReply_WhenTheRunWaitsWithNoQuestionInTheLog_ShouldStillShowTheQuestionAndTheBox', async ({
  mount,
  page,
}) => {
  await page.setViewportSize({ width: 1280, height: 720 });
  await stubRun(page, waitingWith([]));
  await mount(<RitualRunHarness canManage />, route);

  await expect(page.getByTestId(ids.runQuestion)).toContainText(QUESTION);
  await expect(box(page)).toBeEnabled();
  await expect(page.getByTestId(ids.runAnswered)).toHaveCount(0);
});

test('RunReply_WhenTheRunChangesWithTextInTheBox_ShouldNotCarryTheTextToTheOtherRun', async ({
  mount,
  page,
}) => {
  await page.setViewportSize({ width: 1280, height: 720 });
  await stubRun(page, waitingWith([first]));
  await mount(<RitualRunHarness canManage otherRunId="other-run" />, route);

  // Both runs are read once, so switching shows the cached run at once, with no loading in between.
  const toggle = page.getByTestId(runHarnessIds.switch);
  await expect(box(page)).toBeVisible();
  await toggle.click();
  await expect(box(page)).toBeVisible();
  await toggle.click();
  await expect(box(page)).toBeVisible();

  await box(page).fill('for the first run');
  await toggle.click();
  await expect(box(page)).toHaveValue('');
});

test('RunReply_WhenTheNextQuestionComesWhileTheFirstAnswerIsOnItsWay_ShouldSendTheNewAnswerAndKeepItWhenTheFirstOneLands', async ({
  mount,
  page,
}) => {
  await page.setViewportSize({ width: 1280, height: 720 });
  const stub = await stubRun(page, waitingWith([first]));
  const releaseFirst = stub.hold('reply');
  await mount(<RitualRunHarness canManage />, route);
  await box(page).fill('yes, 3.2 is out');
  await send(page).click();
  await expect.poll(() => stub.calls('/reply').length).toBe(1);

  // The answer is still held when a read brings the next question: its box is empty and on.
  const releaseSecond = stub.hold('reply');
  stub.setRun(waitingWith([first, elicitation(3, 'Which branch?')], 'Which branch?'));
  await page.getByTestId(runHarnessIds.refetch).click();
  await expect(page.getByTestId(ids.runQuestion)).toContainText('Which branch?');
  await expect(box(page)).toBeEnabled();
  await expect(box(page)).toHaveValue('');
  await box(page).fill('main');
  await send(page).dblclick();

  await expect.poll(() => stub.calls('/reply').length).toBe(2);
  expect(stub.calls('/reply')[1].body).toEqual({ text: 'main' });

  // The first answer lands, and the read it causes comes back: what is typed and the state of the second are as they were.
  const reads = stub.reads().length;
  releaseFirst();
  await expect.poll(() => stub.reads().length).toBeGreaterThan(reads);
  await expect(box(page)).toHaveValue('main');
  await expect(box(page)).toBeDisabled();
  await expect(send(page)).toBeDisabled();
  await expect(page.getByTestId(ids.runQuestion)).toContainText('Which branch?');
  expect(stub.calls('/reply')).toHaveLength(2);

  releaseSecond();
  await expect.poll(() => stub.reads().length).toBeGreaterThan(reads + 1);
  await expect(box(page)).toHaveValue('');
});
