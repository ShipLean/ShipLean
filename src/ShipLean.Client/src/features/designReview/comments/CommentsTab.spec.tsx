import { expect, test } from '@playwright/experimental-ct-react';
import type { Page } from 'playwright';
import { AppRoutes } from '../../../AppRoutes';
import { stubHub } from '../../retros/ct/retroFixtures';
import { designReviewTestIds as ids } from '../testIds';
import { CommentsVersionHarness } from '../ct/CommentsVersionHarness';
import {
  FIXTURE_PAGE,
  replaceInPage,
  reviewRoute,
  reviewStates,
  stubComment,
  stubReview,
} from '../ct/stubReview';

const fromFrame = (page: Page, message: Record<string, unknown>) =>
  page
    .getByTestId(ids.frame)
    .contentFrame()
    .locator('body')
    .evaluate((_, m) => parent.postMessage({ sl: 1, ...m }, '*'), message);

const open = async (page: Page, mount: (c: React.JSX.Element, o: object) => Promise<unknown>) => {
  await mount(<AppRoutes />, { hooksConfig: { fullWindow: true, route: reviewRoute() } });
  await page.getByTestId(ids.tabComments).click();
  await expect(page.getByTestId(ids.pinsList)).toBeVisible();
};

const row = (page: Page, text: string) => page.getByTestId(ids.pinRow).filter({ hasText: text });

test('CommentsTab_WhenAComment_IsClicked_ShouldTellTheFrameToGoThere', async ({ mount, page }) => {
  await stubReview(page, 'threads');
  await open(page, mount);
  await expect(page.getByTestId(ids.pinRow)).toHaveCount(3);
  await row(page, 'Finish setting up card').getByRole('button').first().click();
  const log = page.getByTestId(ids.frame).contentFrame().locator('#log');
  await expect(log).toContainText('"type":"goto"');
  await expect(log).toContainText('#shot-card');
});

test('CommentsTab_WhenACommentIsSelected_ShouldHighlightItInTheList', async ({ mount, page }) => {
  await stubReview(page, 'threads');
  await open(page, mount);
  await expect(page.getByTestId(ids.pinRow).first()).toHaveAttribute('data-selected', 'false');
  await fromFrame(page, { type: 'pin', id: 'c3' });
  await expect(row(page, 'Say which steps')).toHaveAttribute('data-selected', 'true');
  await expect(page.getByTestId(ids.pinRow).first()).toHaveAttribute('data-selected', 'false');
  // The pin keeps its place among all comments, whichever is selected.
  await expect(row(page, 'Say which steps').getByTestId(ids.pinNumber)).toHaveText('3');
});

// A page that answers neither `track` nor `pins`, so the test's own reports are the only ones.
const QUIET = replaceInPage(
  replaceInPage(FIXTURE_PAGE, "post({ type: 'rect', key: e.data.key, rect: RECT, vh: 600 })", '0'),
  "post({ type: 'pins', found: [], missing: MISSING })",
  '0',
);

test('CommentsTab_WhenTheFrameReportsMissing_ShouldListItAsOutdated', async ({ mount, page }) => {
  await stubReview(page, 'v4', { framePage: QUIET });
  await open(page, mount);
  await expect(page.getByTestId(ids.outdatedRow)).toHaveCount(0);
  await fromFrame(page, { type: 'pins', found: ['c3'], missing: ['c4'] });
  const outdated = page.getByTestId(ids.outdatedRow);
  await expect(outdated).toHaveCount(1);
  await expect(outdated).toContainText('These choices change what they see first');
  await expect(outdated).toContainText('Outdated');
  await expect(outdated.getByTestId(ids.pinNumber)).toHaveText('4');
  // It has no part to go to, so it opens in the list with E3's thread.
  await outdated.getByRole('button').first().click();
  await expect(outdated.getByTestId(ids.thread)).toBeVisible();
  // A later report that finds it again takes the mark away.
  await fromFrame(page, { type: 'pins', found: ['c3', 'c4'], missing: [] });
  await expect(page.getByTestId(ids.outdatedRow)).toHaveCount(0);
});

test('CommentsTab_WhenResolvedByTheAgent_ShouldSaySo', async ({ mount, page }) => {
  await stubReview(page, 'v4');
  await open(page, mount);
  // The list itself says it: the group's header, and in the row the agent's answer with its Agent mark.
  await expect(page.getByTestId(ids.pinsList)).toContainText('Resolved in v4');
  await expect(page.getByTestId(ids.resolvedToggle)).toHaveText('Hide');
  const resolved = row(page, 'Finish setting up card');
  await expect(resolved).toHaveAttribute('data-state', 'resolved');
  await expect(resolved.getByTestId(ids.pinNumber)).toHaveText('1');
  await expect(resolved).toContainText('Closing the card now asks first');
  await expect(resolved).toContainText('Claude');
  await expect(resolved).toContainText('Agent');
  // Selecting it opens its card, whose resolved line names the agent.
  await resolved.getByRole('button').first().click();
  await fromFrame(page, {
    type: 'rect',
    key: 'pick',
    rect: { x: 100, y: 100, w: 50, h: 20 },
    vh: 800,
  });
  await expect(page.getByTestId(ids.threadResolvedMark)).toContainText('Claude');
  await expect(page.getByTestId(ids.threadResolvedMark)).toContainText('Agent');
  await page.getByTestId(ids.resolvedToggle).click();
  await expect(row(page, 'Finish setting up card')).toHaveCount(0);
  await expect(page.getByTestId(ids.resolvedToggle)).toHaveText('Show');
});

test('CommentsTab_WhenAResolvedCommentsPartIsGone_ShouldOpenItsThreadInTheList', async ({
  mount,
  page,
}) => {
  await stubReview(page, 'v4');
  await open(page, mount);
  const two = row(page, 'Where does this come from');
  await expect(two.getByTestId(ids.thread)).toHaveCount(0);
  await two.getByRole('button').first().click();
  await fromFrame(page, { type: 'rect', key: 'pick', rect: null, vh: 800 });
  await expect(two.getByTestId(ids.thread)).toBeVisible();
  await expect(two.getByTestId(ids.threadResolvedMark)).toContainText('Agent');
  await expect(two.getByTestId(ids.pinNumber)).toHaveClass(/border-dashed/);
  await expect(two).toContainText('This text isn’t in v4. The comment was left on v');
  // Its part comes back: the thread goes back to a card.
  await fromFrame(page, {
    type: 'rect',
    key: 'pick',
    rect: { x: 100, y: 100, w: 50, h: 20 },
    vh: 800,
  });
  await expect(two.getByTestId(ids.thread)).toHaveCount(0);
});

test('CommentsTab_WhenOpenAgainIsClicked_ShouldSelectTheComment', async ({ mount, page }) => {
  await stubReview(page, 'v4');
  await page.route('**/api/work-items/*/design/comments/*/reopen', (route) =>
    route.fulfill({ json: stubComment({ id: 'c1' }) }),
  );
  await open(page, mount);
  await row(page, 'Finish setting up card').getByTestId(ids.pinReopen).click();
  await expect(row(page, 'Finish setting up card')).toHaveAttribute('data-selected', 'true');
});

test('CommentsTab_WhenReopenGetsA409_ShouldRefetchWithoutAnError', async ({ mount, page }) => {
  const calls = await stubReview(page, 'v4');
  await page.route('**/api/work-items/*/design/comments/*/reopen', (route) =>
    route.fulfill({
      status: 409,
      contentType: 'application/json',
      body: '{"error":"x","code":"conflict"}',
    }),
  );
  await open(page, mount);
  const before = calls.reads;
  await row(page, 'Finish setting up card').getByTestId(ids.pinReopen).click();
  await expect.poll(() => calls.reads).toBeGreaterThan(before);
  await expect(page.getByTestId(ids.pinReopenError)).toHaveCount(0);
});

test('CommentsTab_WhenADesignReviewChangedEventArrives_ShouldRefetchAndShowTheNewComment', async ({
  mount,
  page,
}) => {
  await stubReview(page, 'rest');
  const hub = await stubHub(page);
  let reads = 0;
  await page.route(
    (url) => url.pathname === '/api/projects/p1/design/reviews/SHIP-104',
    (route) => {
      reads += 1;
      const read = reviewStates.rest();
      if (reads > 1)
        read.comments.push(
          stubComment({ id: 'c9', body: 'A comment from someone else', author: 'Tom Reyes' }),
        );
      return route.fulfill({ json: read });
    },
  );
  await open(page, mount);
  await expect(page.getByTestId(ids.pinRow)).toHaveCount(2);
  await hub.push({
    type: 'designReviewChanged',
    projectId: 'p1',
    clientId: null,
    workItemId: 'f1',
    designName: 'setup-choices.html',
    change: 'comments',
    version: null,
  });
  await expect(page.getByTestId(ids.pinRow)).toHaveCount(3);
  await expect(row(page, 'A comment from someone else')).toBeVisible();
});

test('CommentsTab_WhenAPickLosesItsPart_ShouldNotMarkTheSelectedCommentGone', async ({
  mount,
  page,
}) => {
  await stubReview(page, 'threads');
  await open(page, mount);
  await fromFrame(page, { type: 'pin', id: 'c3' });
  const three = row(page, 'Say which steps');
  await expect(three).toHaveAttribute('data-selected', 'true');
  // Another part is picked, then it goes: that is the pick's card, not the selected comment's.
  await page.getByTestId(ids.frame).contentFrame().locator('#send-picked').click();
  await fromFrame(page, { type: 'rect', key: 'pick', rect: null, vh: 800 });
  await expect(three.getByTestId(ids.pinNumber)).not.toHaveClass(/border-dashed/);
  await expect(three.getByTestId(ids.thread)).toHaveCount(0);
});

test('CommentsTab_WhenTheShownVersionChanges_ShouldOpenTheResolvedGroupOfThatVersion', async ({
  mount,
  page,
}) => {
  await page.route('**/api/**', (route) => route.fulfill({ json: {} }));
  const component = await mount(<CommentsVersionHarness />);
  await expect(component.getByTestId(ids.resolvedToggle)).toHaveText('Show');
  await component.getByTestId('show-v4').click();
  await expect(component.getByTestId(ids.resolvedToggle)).toHaveText('Hide');
});
