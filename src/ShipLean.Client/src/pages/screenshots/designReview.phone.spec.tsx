import { expect } from '@playwright/experimental-ct-react';
import { designReviewTestIds as ids } from '../../features/designReview/testIds';
import {
  reviewRoute,
  stubReview,
  type ReviewStateName,
} from '../../features/designReview/ct/stubReview';
import { designReviewPhonePage, designReviewV4Page } from './fixtures/designReview.phone';
import { phonePageShots } from './shootPhone';
import type { Page } from './shoot';

// The review page on a phone, one shot per design/mobile/images/design-review*: reading, confirming (choice), commenting
// (pick), after v4 (comments) and sending (send). Regenerate with
// scripts/update-page-shots.sh src/pages/screenshots/designReview.phone.spec.tsx.

const arrange = (state: ReviewStateName) => async (page: Page) => {
  await stubReview(page, state, {
    framePage: state === 'v4' ? designReviewV4Page : designReviewPhonePage,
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
    name: 'design-review-comments',
    route: reviewRoute(),
    shell: true,
    arrange: arrange('v4'),
    ready: frameReady,
    act: async (page) => {
      await page.getByTestId(ids.mobileComments).click();
      await expect(page.getByTestId(ids.sheetTitle)).toHaveText('Comments');
      await expect(page.getByTestId(ids.pinRow).first()).toBeVisible();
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
