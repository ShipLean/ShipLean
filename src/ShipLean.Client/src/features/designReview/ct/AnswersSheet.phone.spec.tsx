import { expect, test } from '@playwright/experimental-ct-react';
import { AppRoutes } from '../../../AppRoutes';
import { designReviewTestIds as ids } from '../testIds';
import { reviewRoute, reviewStates, stubReview } from './stubReview';

const page1 = `<!doctype html><html><body><button id="choose" type="button">choose</button><pre id="log"></pre>
<script>
const post = (m) => parent.postMessage({ sl: 1, ...m }, '*');
document.getElementById('choose').onclick = () => post({ type: 'choice', q: 'D4', value: 'recommended', label: 'x' });
addEventListener('message', (e) => { if (e.source !== parent || !e.data || e.data.sl !== 1) return; document.getElementById('log').textContent += JSON.stringify(e.data) + '\\n'; });
post({ type: 'ready' });
</script></body></html>`;

test('AnswersSheet_OnAPhone_ShouldConfirmFromTheSheet', async ({ mount, page }) => {
  const calls = await stubReview(page, 'choice', { framePage: page1 });
  await mount(<AppRoutes />, { hooksConfig: { route: reviewRoute() } });
  await page.getByTestId(ids.frame).contentFrame().locator('#choose').click();
  await expect(page.getByTestId(ids.sheetTitle)).toHaveText('Answers');
  await expect(page.getByTestId(ids.sheet).getByTestId(ids.answerLabel).first()).toHaveText(
    'A card on Recordings',
  );
  await page.getByTestId(ids.answerConfirm).click();
  await expect(page.getByTestId(ids.answerConfirm)).toHaveCount(0);
  await expect(page.getByTestId(ids.answerConfirmed)).toHaveText('D4 answered on SHIP-104');
  await expect(page.getByTestId(ids.tabAnswersCount)).toHaveAttribute('data-tone', 'plain');
  expect(calls.writes.filter((path) => path.endsWith('/answers'))).toHaveLength(1);
});

test('AnswersSheet_OnAPhone_WhenAChoiceArrives_ShouldOpenTheAnswersSheet', async ({
  mount,
  page,
}) => {
  await stubReview(page, 'choice', { framePage: page1 });
  await mount(<AppRoutes />, { hooksConfig: { route: reviewRoute() } });
  await expect(page.getByTestId(ids.sheet)).toHaveCount(0);
  await page.getByTestId(ids.frame).contentFrame().locator('#choose').click();
  await expect(page.getByTestId(ids.sheetTitle)).toHaveText('Answers');
  await expect(page.getByTestId(ids.tabAnswersCount)).toHaveText('1');
  await expect(page.getByTestId(ids.tabAnswersCount)).toHaveAttribute('data-tone', 'warn');
});

test('AnswersSheet_OnAPhone_ShouldTellTheFrameTheSettledAsks', async ({ mount, page }) => {
  const settled = reviewStates.rest();
  settled.asks = settled.asks.map((ask) =>
    ask.ref === 'D4' ? { ...ask, settledLabel: 'Only in Settings' } : ask,
  );
  await stubReview(page, 'rest', { review: settled, framePage: page1 });
  await mount(<AppRoutes />, { hooksConfig: { route: reviewRoute() } });
  await expect(page.getByTestId(ids.sheet)).toHaveCount(0);
  await expect(page.getByTestId(ids.frame).contentFrame().locator('#log')).toContainText(
    '"D4":{"value":"alternative:1","label":"Only in Settings","done":true}',
  );
});
