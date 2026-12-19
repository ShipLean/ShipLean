import { expect, test } from '@playwright/experimental-ct-react';
import { designReviewTestIds as ids } from '../../features/designReview/testIds';
import {
  REVIEW_DESIGN,
  reviewRoute,
  stubReview,
  type ReviewStateName,
} from '../../features/designReview/ct/stubReview';
import { designReviewPhonePage, designReviewV4Page } from './fixtures/designReview.phone';
import { AppRoutes } from '../../AppRoutes';
import { stubHub } from '../../features/retros/ct/retroFixtures';
import { realtimeTestIds } from '../../features/realtime/testIds';
import { liveDotMask, phonePageShots } from './shootPhone';
import type { Page } from './shoot';

// The review page on a phone, one shot per design/mobile/images/design-review*: reading, confirming (choice), commenting
// (pick), after v4 (comments) and sending (send). Regenerate with
// scripts/update-page-shots.sh src/pages/screenshots/designReview.phone.spec.tsx.

const arrange = (state: ReviewStateName) => async (page: Page) => {
  await stubReview(page, state, {
    framePage: designReviewPhonePage,
  });
};

const frameReady = async (page: Page) => {
  await expect(page.getByTestId(ids.mobileBar)).toBeVisible();
  await expect(page.getByTestId(ids.frame).contentFrame().locator('#title')).toBeVisible();
};

phonePageShots([
  {
    name: 'design-review',
    route: reviewRoute(),
    shell: true,
    arrange: arrange('rest'),
    ready: frameReady,
  },
  {
    name: 'design-review-choice',
    route: reviewRoute(),
    shell: true,
    arrange: arrange('choice'),
    ready: frameReady,
    act: async (page) => {
      await page
        .getByTestId(ids.frame)
        .contentFrame()
        .locator('#send-choice')
        .evaluate((button: HTMLElement) => {
          button.click();
        });
      await expect(page.getByTestId(ids.sheetTitle)).toHaveText('Answers');
      await expect(page.getByTestId(ids.answerConfirm)).toBeVisible();
    },
  },
  {
    name: 'design-review-pick',
    route: reviewRoute(),
    shell: true,
    arrange: arrange('pick'),
    ready: frameReady,
    act: async (page) => {
      await page
        .getByTestId(ids.frame)
        .contentFrame()
        .locator('#send-picked')
        .evaluate((button: HTMLElement) => {
          button.click();
        });
      await expect(page.getByTestId(ids.sheet).getByTestId(ids.card)).toBeVisible();
      await page
        .getByTestId(ids.cardInput)
        .fill('Does it come back after you close it and then skip another step?');
    },
  },
  {
    name: 'design-review-send',
    route: reviewRoute(),
    shell: true,
    arrange: arrange('send'),
    ready: frameReady,
    act: async (page) => {
      await page.getByTestId(ids.mobileAgent).click();
      await expect(page.getByTestId(ids.sheetTitle)).toHaveText('Agent');
      await page
        .getByTestId(ids.agentMessage)
        .fill('Keep the pictures at this size. They’re easy to compare.');
    },
  },
]);

// After v4 (design-review-comments): the page is open on v3 when v4 arrives, so the banner says "v4 is here". The hub is
// stubbed Live to raise that event, so this is its own test: phonePageShots asserts the Live dot is offline. The dot is masked.
for (const theme of ['light', 'dark'] as const) {
  test(`PagePhone_WhenV4ArrivesWithTheCommentsOpen_ShouldMatchItsScreenshot_design-review-comments_${theme}`, async ({
    mount,
    page,
  }) => {
    await page.emulateMedia({ colorScheme: theme, reducedMotion: 'reduce' });
    await stubReview(page, 'ready', { framePage: designReviewV4Page });
    const hub = await stubHub(page);
    await mount(<AppRoutes />, { hooksConfig: { route: reviewRoute() } });
    await frameReady(page);
    await expect(page.getByTestId(realtimeTestIds.liveDot)).toHaveAttribute('data-state', 'live');
    await page.getByTestId(ids.mobileComments).click();
    await expect(page.getByTestId(ids.sheetTitle)).toHaveText('Comments');
    await hub.push({
      type: 'designReviewChanged',
      projectId: 'p1',
      clientId: null,
      workItemId: 'f1',
      designName: REVIEW_DESIGN,
      change: 'version',
      version: 4,
    });
    await expect(page.getByTestId(ids.versionBanner)).toContainText('v4 is here');
    await expect(page.getByTestId(ids.versionBanner)).toContainText(
      'Mei’s newer comment is about text that’s gone',
    );
    await page
      .getByTestId(ids.pinRow)
      .filter({ hasText: 'Cost: most people' })
      .getByTestId(ids.pinAnchor)
      .click();
    await expect(page.getByTestId(ids.threadReplyInput)).toBeVisible();
    await expect(page.getByTestId(ids.threadResolve)).toBeVisible();
    await expect(page).toHaveScreenshot(`design-review-comments.${theme}.png`, {
      animations: 'disabled',
      mask: await liveDotMask(page),
    });
  });
}
