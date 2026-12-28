import { expect, test } from '@playwright/experimental-ct-react';
import type { Page } from 'playwright';
import { AppRoutes } from '../../../AppRoutes';
import { designReviewTestIds as ids } from '../testIds';
import {
  FIXTURE_PAGE,
  replaceInPage,
  reviewRoute,
  reviewStates,
  stubComment,
  stubReview,
} from '../ct/stubReview';

// A page that never answers `track`: these tests send the rects themselves.
const SILENT = replaceInPage(
  FIXTURE_PAGE,
  "post({ type: 'rect', key: e.data.key, rect: RECT, vh: 600 })",
  '0',
);

const anchor = {
  selector: '#cost-card',
  name: null,
  textStart: null,
  textEnd: null,
  quote: 'Cost: takes space above the first recording',
  snippet: '<p>Cost</p>',
};

// Sends a message to the parent from inside the frame, as the page's script does.
const fromFrame = (page: Page, message: Record<string, unknown>) =>
  page
    .getByTestId(ids.frame)
    .contentFrame()
    .locator('body')
    .evaluate((_, m) => parent.postMessage({ sl: 1, ...m }, '*'), message);

const pick = (page: Page, rect = { x: 100, y: 200, w: 50, h: 20 }) =>
  fromFrame(page, { type: 'picked', anchor, rect });

const rectOf = (page: Page, rect: { x: number; y: number; w: number; h: number } | null) =>
  fromFrame(page, { type: 'rect', key: 'pick', rect, vh: 800 });

async function boxes(page: Page) {
  const host = await page.getByTestId(ids.frameHost).boundingBox();
  const card = await page.getByTestId(ids.card).boundingBox();
  if (host === null || card === null) throw new Error('no box');
  return { host, card };
}

test('Card_WhenThePageIsPicked_ShouldOpenBesideThePart', async ({ mount, page }) => {
  await stubReview(page, 'rest', { framePage: SILENT });
  await mount(<AppRoutes />, { hooksConfig: { fullWindow: true, route: reviewRoute() } });
  await pick(page);
  await expect(page.getByTestId(ids.card)).toBeVisible();
  await expect(page.getByTestId(ids.cardQuote)).toHaveText(anchor.quote);
  const { host, card } = await boxes(page);
  expect(card.x - host.x).toBeGreaterThanOrEqual(100 + 50 + 20);
  expect(Math.abs(card.y - host.y - 200)).toBeLessThan(2);
});

test('Card_WhenPosted_ShouldSendTheAnchorAndBody', async ({ mount, page }) => {
  await stubReview(page, 'rest');
  const bodies: unknown[] = [];
  await page.route('**/api/work-items/*/design/comments', (route) => {
    bodies.push(route.request().postDataJSON());
    return route.fulfill({ json: stubComment({ id: 'c1' }) });
  });
  await mount(<AppRoutes />, { hooksConfig: { fullWindow: true, route: reviewRoute() } });
  await pick(page);
  await expect(page.getByTestId(ids.cardPost)).toBeDisabled();
  await page.getByTestId(ids.cardInput).fill('  Does it come back?  ');
  await page.getByTestId(ids.cardPost).click();
  await expect(page.getByTestId(ids.thread)).toBeVisible();
  expect(bodies).toEqual([
    {
      designName: 'setup-choices.html',
      attachmentId: 'att-3',
      anchor,
      body: 'Does it come back?',
    },
  ]);
});

test('Card_WhenThePartScrolls_ShouldFollowIt', async ({ mount, page }) => {
  await stubReview(page, 'rest', { framePage: SILENT });
  await mount(<AppRoutes />, { hooksConfig: { fullWindow: true, route: reviewRoute() } });
  await pick(page);
  await expect(page.getByTestId(ids.card)).toBeVisible();
  const before = await boxes(page);
  await rectOf(page, { x: 100, y: 120, w: 50, h: 20 });
  await expect(async () => {
    const after = await boxes(page);
    expect(Math.round(before.card.y - after.card.y)).toBe(80);
  }).toPass();
});

test('Card_WhenTheRectIsOffTheFrame_ShouldStayInside', async ({ mount, page }) => {
  await stubReview(page, 'rest');
  await mount(<AppRoutes />, { hooksConfig: { fullWindow: true, route: reviewRoute() } });
  await pick(page, { x: 90000, y: -5000, w: 50, h: 20 });
  await expect(page.getByTestId(ids.card)).toBeVisible();
  const { host, card } = await boxes(page);
  expect(card.x).toBeGreaterThanOrEqual(host.x - 1);
  expect(card.y).toBeGreaterThanOrEqual(host.y - 1);
  expect(card.x + card.width).toBeLessThanOrEqual(host.x + host.width + 1);
  expect(card.y + card.height).toBeLessThanOrEqual(host.y + host.height + 1);
});

test('Card_WhenThePartIsGone_ShouldHideAndKeepTheText', async ({ mount, page }) => {
  await stubReview(page, 'rest');
  await mount(<AppRoutes />, { hooksConfig: { fullWindow: true, route: reviewRoute() } });
  await pick(page);
  await page.getByTestId(ids.cardInput).fill('half written');
  await rectOf(page, null);
  // D33: the card stays, inside the frame, with the text; the comment can still be posted (as outdated) or cancelled.
  await expect(page.getByTestId(ids.cardInput)).toHaveValue('half written');
  await expect(page.getByText("This part isn't in this version")).toBeVisible();
  const { host, card } = await boxes(page);
  expect(card.x).toBeGreaterThanOrEqual(host.x - 1);
  expect(card.y).toBeGreaterThanOrEqual(host.y - 1);
  expect(card.x + card.width).toBeLessThanOrEqual(host.x + host.width + 1);
  await expect(page.getByTestId(ids.cardPost)).toBeEnabled();
  await rectOf(page, { x: 100, y: 200, w: 50, h: 20 });
  await expect(page.getByTestId(ids.cardInput)).toHaveValue('half written');
  await expect(page.getByText("This part isn't in this version")).toHaveCount(0);
});

test('Card_WhenThePartIsGone_ShouldCancel', async ({ mount, page }) => {
  await stubReview(page, 'rest');
  await mount(<AppRoutes />, { hooksConfig: { fullWindow: true, route: reviewRoute() } });
  await pick(page);
  await page.getByTestId(ids.cardInput).fill('half written');
  await rectOf(page, null);
  await page.getByTestId(ids.cardCancel).click();
  await expect(page.getByTestId(ids.card)).toHaveCount(0);
});

test('Card_WhenPostFails_ShouldShowTheServersWordsInline', async ({ mount, page }) => {
  await stubReview(page, 'rest');
  await page.route('**/api/work-items/*/design/comments', (route) =>
    route.fulfill({
      status: 400,
      json: { error: 'The comment is empty.', code: 'validation', field: 'body' },
    }),
  );
  await mount(<AppRoutes />, { hooksConfig: { fullWindow: true, route: reviewRoute() } });
  await pick(page);
  await page.getByTestId(ids.cardInput).fill('x');
  await page.getByTestId(ids.cardPost).click();
  await expect(page.getByTestId(ids.cardError)).toHaveText('The comment is empty.');
  await expect(page.getByTestId(ids.cardInput)).toHaveValue('x');
});

test('Card_WhenCancelled_ShouldDropTheTextAndClose', async ({ mount, page }) => {
  await stubReview(page, 'rest');
  await mount(<AppRoutes />, { hooksConfig: { fullWindow: true, route: reviewRoute() } });
  await pick(page);
  await page.getByTestId(ids.cardInput).fill('gone');
  await page.getByTestId(ids.cardCancel).click();
  await expect(page.getByTestId(ids.card)).toHaveCount(0);
  await pick(page);
  await expect(page.getByTestId(ids.cardInput)).toHaveValue('');
});

test('Card_WhenACommentIsSelected_ShouldShowItsThread', async ({ mount, page }) => {
  await stubReview(page, 'threads');
  await mount(<AppRoutes />, {
    hooksConfig: { fullWindow: true, route: reviewRoute(undefined, '&comment=c1') },
  });
  await rectOf(page, { x: 100, y: 200, w: 50, h: 20 });
  await expect(page.getByTestId(ids.card)).toBeVisible();
  await expect(page.getByTestId(ids.threadPin)).toHaveText('1');
  await expect(page.getByTestId(ids.threadAnchor)).toHaveText('Finish setting up card');
  await expect(page.getByTestId(ids.threadComment)).toHaveCount(2);
  await expect(page.getByTestId(ids.threadAuthor).nth(1)).toHaveText('Tom Reyes');
  await page.getByTestId(ids.cardClose).click();
  await expect(page.getByTestId(ids.card)).toHaveCount(0);
});

test('Card_ShouldReplyResolveAndReopen', async ({ mount, page }) => {
  await stubReview(page, 'threads');
  const writes: { path: string; body: unknown }[] = [];
  await page.route('**/api/work-items/*/design/comments/c1/*', (route) => {
    const path = new URL(route.request().url()).pathname;
    writes.push({
      path: path.split('/').slice(-2).join('/'),
      body: route.request().postDataJSON(),
    });
    return route.fulfill({ json: stubComment({ id: 'c1' }) });
  });
  await mount(<AppRoutes />, {
    hooksConfig: { fullWindow: true, route: reviewRoute(undefined, '&comment=c1') },
  });
  await rectOf(page, { x: 100, y: 200, w: 50, h: 20 });
  await expect(page.getByTestId(ids.threadReplySend)).toBeDisabled();
  await page.getByTestId(ids.threadReplyInput).fill('Thanks');
  await page.getByTestId(ids.threadReplySend).click();
  await expect(page.getByTestId(ids.threadReplyInput)).toHaveValue('');
  await page.getByTestId(ids.threadResolve).click();
  await expect.poll(() => writes.length).toBe(2);
  expect(writes).toEqual([
    { path: 'c1/replies', body: { body: 'Thanks' } },
    { path: 'c1/resolve', body: null },
  ]);
});

test('Card_WhenResolved_ShouldOpenAgain', async ({ mount, page }) => {
  const read = reviewStates.threads();
  read.comments[0] = {
    ...read.comments[0],
    resolved: { by: 'Claude', byAgent: true, inVersion: 3, label: '10m ago' },
  };
  await stubReview(page, 'threads', { review: read });
  const paths: string[] = [];
  await page.route('**/api/work-items/*/design/comments/c1/reopen', (route) => {
    paths.push(new URL(route.request().url()).pathname.split('/').slice(-2).join('/'));
    return route.fulfill({ json: stubComment({ id: 'c1' }) });
  });
  await mount(<AppRoutes />, {
    hooksConfig: { fullWindow: true, route: reviewRoute(undefined, '&comment=c1') },
  });
  await rectOf(page, { x: 100, y: 200, w: 50, h: 20 });
  await page.getByTestId(ids.threadReopen).click();
  await expect.poll(() => paths).toEqual(['c1/reopen']);
  await expect(page.getByTestId(ids.threadError)).toHaveCount(0);
});

test('Card_WhenAnotherCommentIsSelected_ShouldNotCarryTheReply', async ({ mount, page }) => {
  await stubReview(page, 'threads');
  await mount(<AppRoutes />, {
    hooksConfig: { fullWindow: true, route: reviewRoute(undefined, '&comment=c1') },
  });
  await rectOf(page, { x: 100, y: 200, w: 50, h: 20 });
  await page.getByTestId(ids.threadReplyInput).fill('meant for c1');
  await fromFrame(page, { type: 'pin', id: 'c2' });
  await expect(page.getByTestId(ids.threadPin)).toHaveText('2');
  await expect(page.getByTestId(ids.threadReplyInput)).toHaveValue('');
});

test('Card_WhenAnEarlierCommentIsResolved_ShouldKeepTheOpenOnesNumber', async ({ mount, page }) => {
  const read = reviewStates.threads();
  read.comments[0] = {
    ...read.comments[0],
    resolved: { by: 'Claude', byAgent: true, inVersion: 3, label: '10m ago' },
  };
  await stubReview(page, 'threads', { review: read });
  await mount(<AppRoutes />, {
    hooksConfig: { fullWindow: true, route: reviewRoute(undefined, '&comment=c2') },
  });
  await rectOf(page, { x: 100, y: 200, w: 50, h: 20 });
  await expect(page.getByTestId(ids.threadPin)).toHaveText('2');
});

test('Card_WhenOpenedFromALink_ShouldSwitchToTheCommentsTab', async ({ mount, page }) => {
  await stubReview(page, 'threads');
  await mount(<AppRoutes />, {
    hooksConfig: { fullWindow: true, route: reviewRoute(undefined, '&comment=c1') },
  });
  await expect(page.getByTestId(ids.tabComments)).toHaveAttribute('aria-selected', 'true');
});

test('Card_WhenTheQuoteHasMarkup_ShouldShowItAsText', async ({ mount, page }) => {
  await stubReview(page, 'rest');
  await mount(<AppRoutes />, { hooksConfig: { fullWindow: true, route: reviewRoute() } });
  await fromFrame(page, {
    type: 'picked',
    anchor: { ...anchor, quote: '<img src=x onerror=alert(1)><b>bold</b>' },
    rect: { x: 100, y: 200, w: 50, h: 20 },
  });
  await expect(page.getByTestId(ids.cardQuote)).toHaveText(
    '<img src=x onerror=alert(1)><b>bold</b>',
  );
  await expect(page.getByTestId(ids.cardQuote).locator('b')).toHaveCount(0);
});

test('Card_WhenReopenedAndAlreadyOpen_ShouldRefetchWithoutAnError', async ({ mount, page }) => {
  const read = reviewStates.threads();
  read.comments[0] = {
    ...read.comments[0],
    resolved: { by: 'Claude', byAgent: true, inVersion: 3, label: '10m ago' },
  };
  const calls = await stubReview(page, 'threads', { review: read });
  await page.route('**/api/work-items/*/design/comments/c1/reopen', (route) =>
    route.fulfill({ status: 409, json: { error: 'open', code: 'conflict' } }),
  );
  await mount(<AppRoutes />, {
    hooksConfig: { fullWindow: true, route: reviewRoute(undefined, '&comment=c1') },
  });
  await rectOf(page, { x: 100, y: 200, w: 50, h: 20 });
  await expect(page.getByTestId(ids.threadResolvedMark)).toHaveText(
    'Resolved by Claude Agent in v3 · 10m ago',
  );
  const reads = calls.reads;
  await page.getByTestId(ids.threadReopen).click();
  await expect.poll(() => calls.reads).toBeGreaterThan(reads);
  await expect(page.getByTestId(ids.threadError)).toHaveCount(0);
});
