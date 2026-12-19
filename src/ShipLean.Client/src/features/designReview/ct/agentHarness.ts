import type { Page } from 'playwright';
import type { DesignReviewDto } from '@shiplean/core/api/designReview';
import { reviewStates, stubReview } from './stubReview';
import type { ReviewCalls, ReviewStateName } from './stubReview';

/** Stubs the review for an Agent tab test and records what Send posts. `sendStatus` answers it (a 409 with a code is the busy refusal). */
export async function stubAgent(
  page: Page,
  state: ReviewStateName,
  options: {
    review?: DesignReviewDto;
    sendError?: { status: number; code: string; error: string };
  } = {},
): Promise<{ calls: ReviewCalls; sent: unknown[] }> {
  const review = options.review ?? reviewStates[state]();
  const calls = await stubReview(page, state, { review });
  const sent: unknown[] = [];
  await page.route('**/api/work-items/*/design/batches', (route) => {
    sent.push(route.request().postDataJSON());
    if (options.sendError !== undefined)
      return route.fulfill({
        status: options.sendError.status,
        contentType: 'application/json',
        body: JSON.stringify({ code: options.sendError.code, error: options.sendError.error }),
      });
    return route.fulfill({
      status: 200,
      contentType: 'application/json',
      body: JSON.stringify({
        id: 'b2',
        version: 3,
        sentBy: 'Priya Shah',
        sentLabel: 'just now',
        state: 'sending',
        detail: null,
        returnedVersion: null,
        answers: 1,
        comments: 2,
      }),
    });
  });
  return { calls, sent };
}
