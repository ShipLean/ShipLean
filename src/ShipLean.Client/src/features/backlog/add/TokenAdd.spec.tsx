import { expect, test } from '@playwright/experimental-ct-react';
import type { Page } from 'playwright';
import { AddHereHarness } from '../ct/AddHereHarness';
import { backlogView, itemRow, PROJECT } from '../ct/fixtures';
import { stubBacklog } from '../ct/stubApi';
import { ListMode } from '../list/ListMode';
import { backlogTestIds as ids } from '../testIds';

// Adding items in a project that estimates in tokens.

const route = { hooksConfig: { route: '/p/SHIP/backlogs/stories' } };
type Mount = (node: React.JSX.Element, options?: object) => Promise<unknown>;

async function stub(page: Page) {
  const server = await stubBacklog(page, backlogView([itemRow({ key: 'SHIP-1' })]));
  const project = { ...PROJECT, estimateUnit: 'tokens' };
  await page.route('**/api/projects', (r) => r.fulfill({ json: [project] }));
  return server;
}

/** The list's "+ New" row, where lines are pasted. */
async function open(mount: Mount, page: Page) {
  const server = await stub(page);
  await mount(<ListMode project={PROJECT} />, route);
  await expect(page.getByTestId(ids.row)).toHaveCount(1);
  await page.getByTestId(ids.newItem).click();
  await expect(page.getByTestId(ids.addTitle)).toBeFocused();
  return server;
}

/** The add row below a row, which has the estimate box. */
async function openBelow(mount: Mount, page: Page) {
  const server = await stub(page);
  await mount(<AddHereHarness project={PROJECT} />, route);
  await page.getByTestId(ids.row).click();
  await page.getByTestId('run-command-addBelow').click();
  await expect(page.getByTestId(ids.addPoints)).toHaveAccessibleName('Estimate');
  return server;
}

async function paste(page: Page, text: string) {
  await page.getByTestId(ids.addTitle).evaluate((input, value) => {
    const data = new DataTransfer();
    data.setData('text', value);
    input.dispatchEvent(
      new ClipboardEvent('paste', { clipboardData: data, bubbles: true, cancelable: true }),
    );
  }, text);
  await expect(page.getByTestId(ids.pasteDialog)).toBeVisible();
}

test('AddRow_WhenEstimateTyped_ShouldSendTokens', async ({ mount, page }) => {
  const server = await openBelow(mount, page);

  await page.getByTestId(ids.addTitle).fill('Checkout');
  await page.getByTestId(ids.addPoints).fill('60000');
  await page.getByTestId(ids.addPoints).press('Enter');

  await expect.poll(() => server.adds.length).toBe(1);
  expect(server.adds[0].items[0]).toMatchObject({ estimateTokens: 60_000, points: null });
});

test('AddRow_WhenEstimateInvalid_ShouldKeepTheTextAndSendNothing', async ({ mount, page }) => {
  const server = await openBelow(mount, page);
  await page.getByTestId(ids.addTitle).fill('Checkout');
  await page.getByTestId(ids.addPoints).fill('1,5k');

  await page.getByTestId(ids.addPoints).press('Enter');

  await expect(page.getByTestId(ids.addPoints)).toHaveAttribute('aria-invalid', 'true');
  await expect(page.getByTestId(ids.addPoints)).toHaveValue('1,5k');
  await expect(page.getByTestId(ids.addTitle)).toHaveValue('Checkout');
  expect(server.adds).toHaveLength(0);
});

test('PasteReview_WhenStoryAndTaskHaveEstimates_ShouldSendTokens', async ({ mount, page }) => {
  const server = await open(mount, page);
  await paste(page, 'Checkout\t60000\n  Confirm dialog\t45000');
  const estimates = page.getByTestId(ids.pasteRowPoints);
  await expect(estimates.first()).toHaveAccessibleName('Estimate');

  await page.getByTestId(ids.pasteCreate).click();

  await expect.poll(() => server.adds.length).toBe(1);
  const story = server.adds[0].items[0];
  expect(story).toMatchObject({ estimateTokens: 60_000, points: null });
  expect(story.tasks).toEqual([{ title: 'Confirm dialog', points: null, estimateTokens: 45_000 }]);
});

test('PasteReview_WhenLinesEndInNumbers_ShouldReadOnlyTheSuffixed', async ({ mount, page }) => {
  await open(mount, page);

  await paste(page, 'Write the guide 60k\nSupport HTTP 60');

  const titles = page.getByTestId(ids.pasteRowTitle);
  await expect(titles.nth(0)).toHaveValue('Write the guide');
  await expect(titles.nth(1)).toHaveValue('Support HTTP 60');
  await expect(page.getByTestId(ids.pasteRowPoints).nth(0)).toHaveValue('60k');
  await expect(page.getByTestId(ids.pasteRowPoints).nth(1)).toHaveValue('');
});

test('PasteReview_WhenEstimateInvalid_ShouldHoldCreate', async ({ mount, page }) => {
  await open(mount, page);
  await paste(page, 'One\nTwo');

  await page.getByTestId(ids.pasteRowPoints).nth(0).fill('soon');

  await expect(page.getByTestId(ids.pasteRowPoints).nth(0)).toHaveAttribute('aria-invalid', 'true');
  await expect(page.getByTestId(ids.pasteCreate)).toBeDisabled();
});

test('PasteReview_WhenTheNumberIsLong_ShouldShowAllOfIt', async ({ mount, page }) => {
  await open(mount, page);

  await paste(page, 'One\t123456789\nTwo');

  const estimate = page.getByTestId(ids.pasteRowPoints).nth(0);
  await expect(estimate).toHaveValue('123456789');
  expect(await estimate.evaluate((e) => e.scrollWidth - e.clientWidth)).toBeLessThanOrEqual(0);
});

test('AddRow_WhenPointsProjectTextIsEdited_ShouldStayMarkedInvalid', async ({ mount, page }) => {
  await stubBacklog(page, backlogView([itemRow({ key: 'SHIP-1' })]));
  await mount(<AddHereHarness project={PROJECT} />, route);
  await page.getByTestId(ids.row).click();
  await page.getByTestId('run-command-addBelow').click();
  await page.getByTestId(ids.addTitle).fill('Checkout');
  await page.getByTestId(ids.addPoints).fill('soon');
  await page.getByTestId(ids.addPoints).press('Enter');
  await expect(page.getByTestId(ids.addPoints)).toHaveAttribute('aria-invalid', 'true');

  await page.getByTestId(ids.addPoints).fill('3');

  await expect(page.getByTestId(ids.addPoints)).toHaveAttribute('aria-invalid', 'true');
});
