import { expect, test } from '@playwright/experimental-ct-react';
import type { Page } from 'playwright';
import { AppRoutes } from '../../../AppRoutes';
import { designReviewTestIds as ids } from '../testIds';
import { REVIEW_ITEM, reviewRoute, reviewStates, stubReview } from './stubReview';
import type { ReviewStateName } from './stubReview';

// A frame page that sends the choice it is told to, and logs what the parent sends.
const choicePage = (choice: {
  q: string | null;
  value: string;
  label: string;
}) => `<!doctype html><html><body>
<button id="choose" type="button">choose</button><button id="again" type="button">again</button><pre id="log"></pre>
<script>
const post = (m) => parent.postMessage({ sl: 1, ...m }, '*');
document.getElementById('choose').onclick = () => post({ type: 'choice', ...${JSON.stringify(choice)} });
addEventListener('message', (e) => { if (e.source !== parent || !e.data || e.data.sl !== 1) return; document.getElementById('log').textContent += JSON.stringify(e.data) + '\\n'; });
window.choose = (c) => post({ type: 'choice', ...c });
document.getElementById('again').onclick = () => post({ type: 'ready' });
post({ type: 'ready' });
</script></body></html>`;

type Choice = { q: string | null; value: string; label: string };
const D4: Choice = { q: 'D4', value: 'recommended', label: 'A card on Recordings' };

async function open(
  page: Page,
  mount: (
    c: React.JSX.Element,
    o: { hooksConfig: { fullWindow: true; route: string } },
  ) => Promise<unknown>,
  choice: Choice = D4,
  state: ReviewStateName = 'choice',
) {
  const calls = await stubReview(page, state, { framePage: choicePage(choice) });
  await mount(<AppRoutes />, { hooksConfig: { fullWindow: true, route: reviewRoute() } });
  return { calls, frame: page.getByTestId(ids.frame).contentFrame() };
}

const answerWrites = (writes: string[]) => writes.filter((path) => path.endsWith('/answers'));

test('AnswersTab_WhenTheFrameSendsAChoice_ShouldWaitForConfirm', async ({ mount, page }) => {
  const { calls, frame } = await open(page, mount);
  await expect(page.getByTestId(ids.answerRow)).toHaveCount(3);
  await frame.locator('#choose').click();
  await expect(page.getByTestId(ids.answerConfirm)).toBeVisible();
  await expect(page.getByTestId(ids.answerLabel).first()).toHaveText('A card on Recordings');
  await expect(page.getByTestId(ids.tabAnswersCount)).toHaveText('1');
  await expect(frame.locator('#log')).toContainText(
    '"D4":{"value":"recommended","label":"A card on Recordings","done":false}',
  );
  expect(answerWrites(calls.writes)).toHaveLength(0);
});

test('AnswersTab_WhenConfirmed_ShouldPostTheAnswer', async ({ mount, page }) => {
  const { calls, frame } = await open(page, mount);
  const request = page.waitForRequest((r) => r.url().endsWith('/design/answers'));
  await frame.locator('#choose').click();
  await page.getByTestId(ids.answerConfirm).click();
  expect((await request).postDataJSON()).toMatchObject({
    designName: 'setup-choices.html',
    question: 'D4',
    value: 'recommended',
    label: 'A card on Recordings',
  });
  await expect(page.getByTestId(ids.answerConfirm)).toHaveCount(0);
  expect(answerWrites(calls.writes)).toHaveLength(1);
});

test('AnswersTab_WhenCleared_ShouldPostNothing', async ({ mount, page }) => {
  const { calls, frame } = await open(page, mount);
  await frame.locator('#choose').click();
  await page.getByTestId(ids.answerDiscard).click();
  await expect(page.getByTestId(ids.answerConfirm)).toHaveCount(0);
  await expect(frame.locator('#log')).toContainText('"answers":{}');
  expect(answerWrites(calls.writes)).toHaveLength(0);
});

test('AnswersTab_WhenThePageMislabelsAChoice_ShouldShowTheOptionsOwnText', async ({
  mount,
  page,
}) => {
  const { frame } = await open(page, mount, { q: 'D4', value: 'alternative:1', label: 'Wrong' });
  const request = page.waitForRequest((r) => r.url().endsWith('/design/answers'));
  await frame.locator('#choose').click();
  await expect(page.getByTestId(ids.answerLabel).first()).toHaveText('Only in Settings');
  await expect(page.getByTestId(ids.answerRow).first()).not.toContainText('Wrong');
  await page.getByTestId(ids.answerConfirm).click();
  expect((await request).postDataJSON()).toMatchObject({ label: 'Only in Settings' });
});

test('AnswersTab_WhenTheChoiceIsOwnWords_ShouldShowAndPostTheFullValue', async ({
  mount,
  page,
}) => {
  const words = 'Make it a card, but only after the third recording. '.repeat(4).trim();
  const { frame } = await open(page, mount, { q: 'Q2', value: words, label: 'x' });
  const request = page.waitForRequest((r) => r.url().endsWith('/design/answers'));
  await frame.locator('#choose').click();
  await expect(page.getByTestId(ids.answerLabel).first()).toHaveText(words);
  await page.getByTestId(ids.answerConfirm).click();
  expect((await request).postDataJSON()).toMatchObject({ question: 'Q2', value: words });
});

test('AnswersTab_WhenAChoiceNamesNoAsk_ShouldGoWithTheNextBatchAsNone', async ({ mount, page }) => {
  const { frame } = await open(page, mount, { q: 'D9', value: 'v', label: 'Page <b>label</b>' });
  const request = page.waitForRequest((r) => r.url().endsWith('/design/answers'));
  await frame.locator('#choose').click();
  const row = page.getByTestId(ids.answerRow).first();
  await expect(row).toContainText('Goes with the next batch to the agent');
  await expect(row).toContainText('Page label: Page <b>label</b>');
  await page.getByTestId(ids.answerConfirm).click();
  expect((await request).postDataJSON()).toMatchObject({ question: 'D9', value: 'v' });
});

test('AnswersTab_WhenNoAgent_ShouldStillShowAChoiceThatNamesNoAskAndConfirmItAsNone', async ({
  mount,
  page,
}) => {
  const { frame } = await open(page, mount, { q: null, value: 'v', label: 'L' }, 'none');
  const request = page.waitForRequest((r) => r.url().endsWith('/design/answers'));
  await frame.locator('#choose').click();
  await expect(page.getByTestId(ids.answerRow)).toHaveCount(4);
  const row = page.getByTestId(ids.answerRow).first();
  await expect(row).toContainText('Not a decision or question in this design');
  const list = page.getByTestId(ids.answersList);
  await expect(list).not.toContainText(/agent/i);
  await expect(list).not.toContainText(/batch/i);
  await expect(page.getByTestId(ids.tabAnswersCount)).toHaveText('1');
  await page.getByTestId(ids.answerConfirm).click();
  expect((await request).postDataJSON()).toMatchObject({ question: null, value: 'v' });
});

test('AnswersTab_WhenAnAgentIsConnected_ShouldSayAChoiceThatNamesNoAskGoesWithTheNextBatch', async ({
  mount,
  page,
}) => {
  const { frame } = await open(page, mount, { q: null, value: 'v', label: 'L' });
  await frame.locator('#choose').click();
  await expect(page.getByTestId(ids.answerRow).first()).toContainText(
    'Goes with the next batch to the agent',
  );
});

test('AnswersTab_WhenTwoChoicesArriveOnTheCommentsTab_ShouldKeepBothAndSwitchToAnswers', async ({
  mount,
  page,
}) => {
  const { frame } = await open(page, mount);
  await page.getByTestId(ids.tabComments).click();
  await expect(page.getByTestId(ids.answersList)).toHaveCount(0);
  await frame.locator('#choose').evaluate(() => {
    const w = window as unknown as { choose: (c: object) => void };
    w.choose({ q: 'D4', value: 'recommended', label: 'x' });
    w.choose({ q: 'D5', value: 'alternative:1', label: 'y' });
  });
  await expect(page.getByTestId(ids.answersList)).toBeVisible();
  await expect(page.getByTestId(ids.answerConfirm)).toHaveCount(2);
  await expect(page.getByTestId(ids.tabAnswersCount)).toHaveText('2');
});

test('AnswersTab_WhenTheFrameIsReadyAgain_ShouldSendTheAnswersAgain', async ({ mount, page }) => {
  const { frame } = await open(page, mount);
  const log = frame.locator('#log');
  const sent = async () => ((await log.textContent()) ?? '').split('"type":"answers"').length - 1;
  await expect.poll(sent).toBeGreaterThan(0);
  const before = await sent();
  await frame.locator('#again').click();
  await expect.poll(sent).toBeGreaterThan(before);
});

test('AnswersTab_WhenANewerVersionWaits_ShouldPostTheShownVersion', async ({ mount, page }) => {
  const { frame } = await open(page, mount);
  await frame.locator('#choose').click();
  await expect(page.getByTestId(ids.answerConfirm)).toBeVisible();
  // The read moves to v4 (a refetch after a lost race) while the page still shows v3: Confirm posts the shown v3.
  let posts = 0;
  await page.route('**/api/work-items/*/design/answers', (route) => {
    posts += 1;
    if (posts > 1) return route.fallback();
    return route.fulfill({
      status: 409,
      contentType: 'application/json',
      body: JSON.stringify({ error: 'settled', code: 'conflict' }),
    });
  });
  await page.route(
    (url) => url.pathname.endsWith(`/design/reviews/${REVIEW_ITEM}`),
    (route) =>
      route.fulfill({
        status: 200,
        contentType: 'application/json',
        body: JSON.stringify(reviewStates.v4()),
      }),
  );
  await page.getByTestId(ids.answerConfirm).click();
  await expect.poll(() => posts).toBe(1);
  await expect(page.getByTestId(ids.answerConfirm)).toBeVisible();
  const request = page.waitForRequest((r) => r.url().endsWith('/design/answers'));
  await page.getByTestId(ids.answerConfirm).click();
  expect((await request).postDataJSON()).toMatchObject({ attachmentId: 'att-3' });
});

test('AnswersTab_WhenConfirmed_ShouldShowTheToast', async ({ mount, page }) => {
  const { frame } = await open(page, mount);
  await frame.locator('#choose').click();
  await page.getByTestId(ids.answerConfirm).click();
  await expect(page.getByText(`D4 answered on ${REVIEW_ITEM}`)).toBeVisible();
});

test('AnswersTab_WhenAnswersChange_ShouldTellTheFrame', async ({ mount, page }) => {
  const settled = reviewStates.rest();
  settled.asks = settled.asks.map((ask) =>
    ask.ref === 'D4' ? { ...ask, settledLabel: 'A card on Recordings' } : ask,
  );
  settled.answers = [
    {
      id: 'a1',
      question: 'D4',
      value: 'recommended',
      label: 'A card on Recordings',
      recordedAs: 'decision',
      author: 'Priya Shah',
      createdLabel: '10:09',
      sent: false,
    },
  ];
  await stubReview(page, 'rest', { review: settled, framePage: choicePage(D4) });
  await mount(<AppRoutes />, { hooksConfig: { fullWindow: true, route: reviewRoute() } });
  await expect(page.getByTestId(ids.frame).contentFrame().locator('#log')).toContainText(
    '"D4":{"value":"recommended","label":"A card on Recordings","done":true}',
  );
  await expect(page.getByTestId(ids.answerConfirm)).toHaveCount(0);
  await expect(page.getByTestId(ids.answerRow).first()).toContainText('Priya Shah · 10:09');
});

test('AnswersTab_WhenTheAskIsSettled_ShouldOfferNoConfirm', async ({ mount, page }) => {
  const settled = reviewStates.rest();
  settled.asks = settled.asks.map((ask) =>
    ask.ref === 'D4' ? { ...ask, settledLabel: 'Only in Settings' } : ask,
  );
  await stubReview(page, 'rest', { review: settled, framePage: choicePage(D4) });
  await mount(<AppRoutes />, { hooksConfig: { fullWindow: true, route: reviewRoute() } });
  await page.getByTestId(ids.frame).contentFrame().locator('#choose').click();
  await expect(page.getByTestId(ids.answerConfirm)).toHaveCount(0);
  await expect(page.getByTestId(ids.answerLabel).first()).toHaveText('Only in Settings');
});

test('AnswersTab_WhenAConfirmRacesASettle_ShouldRefetchWithoutAnError', async ({ mount, page }) => {
  const { frame } = await open(page, mount);
  const settled = reviewStates.choice();
  settled.asks = settled.asks.map((ask) =>
    ask.ref === 'D4' ? { ...ask, settledLabel: 'Only in Settings' } : ask,
  );
  await page.route('**/api/work-items/*/design/answers', (route) =>
    route.fulfill({
      status: 409,
      contentType: 'application/json',
      body: JSON.stringify({ error: 'settled', code: 'conflict' }),
    }),
  );
  await frame.locator('#choose').click();
  let reads = 0;
  // The second read has the ask settled elsewhere.
  await page.route(
    (url) => url.pathname.endsWith(`/design/reviews/${REVIEW_ITEM}`),
    (route) => {
      reads += 1;
      return route.fulfill({
        status: 200,
        contentType: 'application/json',
        body: JSON.stringify(settled),
      });
    },
  );
  await page.getByTestId(ids.answerConfirm).click();
  await expect.poll(() => reads).toBeGreaterThan(0);
  await expect(page.getByTestId(ids.answerError)).toHaveCount(0);
  await expect(page.getByTestId(ids.answerConfirm)).toHaveCount(0);
  await expect(page.getByTestId(ids.answerRow).first()).toHaveAttribute('data-state', 'settled');
});

test('AnswersTab_WhenConfirmFails_ShouldShowRetry', async ({ mount, page }) => {
  const { frame } = await open(page, mount);
  await page.route('**/api/work-items/*/design/answers', (route) =>
    route.fulfill({
      status: 500,
      contentType: 'application/json',
      body: JSON.stringify({ error: 'boom', code: 'internal' }),
    }),
  );
  await frame.locator('#choose').click();
  await page.getByTestId(ids.answerConfirm).click();
  await expect(page.getByTestId(ids.answerError)).toBeVisible();
  await expect(page.getByTestId(ids.answerRetry)).toBeVisible();
});

test('AnswersTab_WhenThereAreNoAsks_ShouldSayTheDesignNamesNone', async ({ mount, page }) => {
  const review = { ...reviewStates.rest(), asks: [] };
  await stubReview(page, 'rest', { review });
  await mount(<AppRoutes />, { hooksConfig: { fullWindow: true, route: reviewRoute() } });
  await expect(page.getByTestId(ids.answersEmpty)).toBeVisible();
});
