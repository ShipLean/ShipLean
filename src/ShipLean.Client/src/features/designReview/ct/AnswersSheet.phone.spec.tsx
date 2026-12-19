import { expect, test } from '@playwright/experimental-ct-react';
import { AppRoutes } from '../../../AppRoutes';
import { designReviewTestIds as ids } from '../testIds';
import { reviewRoute, stubReview } from './stubReview';

const page1 = `<!doctype html><html><body><button id="choose" type="button">choose</button>
<script>
const post = (m) => parent.postMessage({ sl: 1, ...m }, '*');
document.getElementById('choose').onclick = () => post({ type: 'choice', q: 'D4', value: 'recommended', label: 'x' });
post({ type: 'ready' });
</script></body></html>`;

test('AnswersSheet_OnAPhone_ShouldConfirmFromTheSheet', async ({ mount, page }) => {
  const calls = await stubReview(page, 'choice', { framePage: page1 });
  await mount(<AppRoutes />, { hooksConfig: { route: reviewRoute() } });
  await page.getByTestId(ids.frame).contentFrame().locator('#choose').click();
  await page.getByTestId(ids.mobileAnswers).click();
  await expect(page.getByTestId(ids.sheetTitle)).toHaveText('Answers');
  await expect(page.getByTestId(ids.sheet).getByTestId(ids.answerLabel).first()).toHaveText(
    'A card on Recordings',
  );
  await page.getByTestId(ids.answerConfirm).click();
  await expect(page.getByTestId(ids.answerConfirm)).toHaveCount(0);
  await expect(page.getByTestId(ids.mobileAnswers)).not.toContainText('1');
  expect(calls.writes.filter((path) => path.endsWith('/answers'))).toHaveLength(1);
});
