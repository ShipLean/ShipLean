import { expect, test } from '@playwright/experimental-ct-react';
import type { TokenEstimateDto } from '@shiplean/core/api/estimates';
import { TOKEN_SAMPLES, withTokens } from '../../../components/estimate/ct/tokenSamples';
import { estimateTestIds } from '../../../components/estimate/testIds';
import { backlogView, itemRow, PROJECT, treeRows } from '../ct/fixtures';
import { stubBacklog } from '../ct/stubApi';
import { ListMode } from '../list/ListMode';
import { backlogTestIds as ids } from '../testIds';
import { TreeMode } from '../tree/TreeMode';

// The Stories List and Tree in a project that estimates in tokens.

type Page = Parameters<Parameters<typeof test>[2]>[0]['page'];

const route = { hooksConfig: { route: '/p/SHIP/backlogs/stories' } };

const row = (n: number, tokens: TokenEstimateDto) =>
  withTokens(itemRow({ key: `SHIP-${n}`, rank: n, revision: 4 }), tokens);

const view = (...all: TokenEstimateDto[]) =>
  backlogView(all.map((tokens, i) => row(i + 1, tokens)));

async function stubTokens(page: Page, backlog: ReturnType<typeof backlogView>) {
  const server = await stubBacklog(page, backlog);
  const project = { ...PROJECT, estimateUnit: 'tokens' };
  await page.route('**/api/projects', (r) => r.fulfill({ json: [project] }));
  await page.route('**/api/projects/by-key/SHIP', (r) => r.fulfill({ json: project }));
  return server;
}

const cell = (page: Page, at: number) => page.getByTestId(ids.row).nth(at).getByTestId(ids.points);

test('sum_whenRowHasNoOwn', async ({ mount, page }) => {
  await stubTokens(page, view(TOKEN_SAMPLES.sumOnly, TOKEN_SAMPLES.none));
  await mount(<ListMode project={PROJECT} />, route);

  await expect(cell(page, 0).getByTestId(estimateTestIds.sum)).toHaveText('Σ590k');
  await expect(cell(page, 0).getByTestId(estimateTestIds.missing)).toHaveText('+1?');
  await expect(cell(page, 0).getByTestId(estimateTestIds.own)).toHaveCount(0);
  await expect(cell(page, 1).getByTestId(estimateTestIds.none)).toHaveText('?');
});

test('ownWins_andShowsTheSum', async ({ mount, page }) => {
  await stubTokens(page, view(TOKEN_SAMPLES.ownAndSum));
  await mount(<ListMode project={PROJECT} />, route);

  await expect(cell(page, 0).getByTestId(estimateTestIds.own)).toHaveText('600k');
  await expect(cell(page, 0).getByTestId(estimateTestIds.sum)).toHaveText('Σ750k');

  await cell(page, 0).click();
  await expect(page.getByTestId(estimateTestIds.input)).toHaveValue('600k');
});

test('typing60k_sends60000', async ({ mount, page }) => {
  const server = await stubTokens(page, view(TOKEN_SAMPLES.none, TOKEN_SAMPLES.own));
  await mount(<ListMode project={PROJECT} />, route);

  await cell(page, 0).click();
  await page.getByTestId(estimateTestIds.input).fill('60k');
  await page.getByTestId(estimateTestIds.input).press('Enter');

  await expect.poll(() => server.patches.length).toBe(1);
  expect(server.patches[0].body).toMatchObject({
    expectedRevision: 4,
    changes: { estimateTokens: { value: 60000 }, points: null },
  });
  // The walk to the next row opens its field on its own number.
  await expect(page.getByTestId(ids.row).nth(1).getByTestId(estimateTestIds.input)).toHaveValue(
    '600k',
  );
});

test('typingADigit_onAFocusedRow_startsTheTokenInput', async ({ mount, page }) => {
  await stubTokens(page, view(TOKEN_SAMPLES.own));
  await mount(<ListMode project={PROJECT} />, route);

  await page.getByTestId(ids.row).nth(0).focus();
  await page.keyboard.press('7');

  await expect(page.getByTestId(estimateTestIds.input)).toHaveValue('7');
  await expect(page.getByTestId(ids.pointsInput)).toHaveCount(0);
});

test('openingAndLeaving_sendsNothing_andKeepsEveryDigit', async ({ mount, page }) => {
  const exact = { ...TOKEN_SAMPLES.own, own: 123_456, left: 123_456 };
  const server = await stubTokens(page, view(exact, TOKEN_SAMPLES.none));
  await mount(<ListMode project={PROJECT} />, route);

  await cell(page, 0).click();
  await expect(page.getByTestId(estimateTestIds.input)).toHaveValue('123456');
  await page.getByTestId(estimateTestIds.input).press('Enter');

  // The walk has moved to the next row, so the first one is settled.
  await expect(page.getByTestId(ids.row).nth(1).getByTestId(estimateTestIds.input)).toBeFocused();
  await expect(cell(page, 0)).toHaveText('123k');
  expect(server.patches).toHaveLength(0);
});

test('clearing_sendsNull_andTheSumReturns', async ({ mount, page }) => {
  const server = await stubTokens(page, view(TOKEN_SAMPLES.ownAndSum));
  let release: () => void = () => undefined;
  const held = new Promise<void>((resolve) => {
    release = resolve;
  });
  await page.route('**/api/work-items/*', async (r) => {
    server.patches.push({ url: r.request().url(), body: r.request().postDataJSON() });
    await held;
    await r.fulfill({ json: { id: 'x', key: 'x', revision: 5, changes: [], notices: [] } });
  });
  await mount(<ListMode project={PROJECT} />, route);

  await cell(page, 0).click();
  await page.getByTestId(estimateTestIds.input).fill('');
  await page.getByTestId(estimateTestIds.input).press('Enter');

  await expect.poll(() => server.patches.length).toBe(1);
  expect(server.patches[0].body).toMatchObject({ changes: { estimateTokens: { value: null } } });
  // Still saving: the row already shows what is left without its own number.
  await expect(cell(page, 0).getByTestId(estimateTestIds.own)).toHaveCount(0);
  await expect(cell(page, 0).getByTestId(estimateTestIds.sum)).toHaveText('Σ750k');
  release();
});

/** Holds the next writes until `release` is called, then answers with `status`. */
async function holdWrites(page: Page, status = 200) {
  const writes: unknown[] = [];
  let release: () => void = () => undefined;
  const held = new Promise<void>((resolve) => {
    release = resolve;
  });
  await page.route('**/api/work-items/*', async (r) => {
    writes.push(r.request().postDataJSON());
    await held;
    await r.fulfill({
      status,
      json:
        status === 200
          ? { id: 'x', key: 'x', revision: 5, changes: [], notices: [] }
          : { code: 'error', message: 'No' },
    });
  });
  return { writes, release: () => release() };
}

test('whileSaving_theSumTurnsAmber_fromTheNewOwnNumber', async ({ mount, page }) => {
  await stubTokens(page, view(TOKEN_SAMPLES.ownAndSum));
  const held = await holdWrites(page);
  await mount(<ListMode project={PROJECT} />, route);
  const sum = cell(page, 0).getByTestId(estimateTestIds.sum);
  await expect(sum).not.toHaveClass(/text-caution/);

  // 750k is more than 25 % over 500k.
  await cell(page, 0).click();
  await page.getByTestId(estimateTestIds.input).fill('500k');
  await page.getByTestId(estimateTestIds.input).press('Enter');

  await expect.poll(() => held.writes.length).toBe(1);
  await expect(cell(page, 0).getByTestId(estimateTestIds.own)).toHaveText('500k');
  await expect(sum).toHaveClass(/text-caution/);
  held.release();
});

test('whileSaving_theSumStopsBeingAmber_whenTheNewOwnNumberCoversIt', async ({ mount, page }) => {
  await stubTokens(page, view({ ...TOKEN_SAMPLES.ownAndSum, own: 500_000, sumOver: true }));
  const held = await holdWrites(page);
  await mount(<ListMode project={PROJECT} />, route);
  const sum = cell(page, 0).getByTestId(estimateTestIds.sum);
  await expect(sum).toHaveClass(/text-caution/);

  // 750k is exactly 25 % over 600k, which is not more.
  await cell(page, 0).click();
  await page.getByTestId(estimateTestIds.input).fill('600k');
  await page.getByTestId(estimateTestIds.input).press('Enter');

  await expect.poll(() => held.writes.length).toBe(1);
  await expect(cell(page, 0).getByTestId(estimateTestIds.own)).toHaveText('600k');
  await expect(sum).not.toHaveClass(/text-caution/);
  held.release();
});

test('failedWrite_dropsTheNewNumber_andShowsTheReadOne', async ({ mount, page }) => {
  await stubTokens(page, view(TOKEN_SAMPLES.own));
  const held = await holdWrites(page, 500);
  await mount(<ListMode project={PROJECT} />, route);

  await cell(page, 0).click();
  await page.getByTestId(estimateTestIds.input).fill('60k');
  await page.getByTestId(estimateTestIds.input).press('Enter');
  await expect(cell(page, 0).getByTestId(estimateTestIds.own)).toHaveText('60k');
  held.release();

  await expect(cell(page, 0).getByTestId(estimateTestIds.own)).toHaveText('600k');
});

test('invalid_sendsNothing', async ({ mount, page }) => {
  const server = await stubTokens(page, view(TOKEN_SAMPLES.none));
  await mount(<ListMode project={PROJECT} />, route);

  await cell(page, 0).click();
  await page.getByTestId(estimateTestIds.input).fill('1,5k');
  await page.getByTestId(estimateTestIds.input).press('Enter');

  await expect(page.getByTestId(estimateTestIds.input)).toHaveAttribute('aria-invalid', 'true');
  await expect(page.getByTestId(estimateTestIds.input)).toHaveValue('1,5k');
  expect(server.patches).toHaveLength(0);
});

test('afterAWrite_theViewIsReadAgain', async ({ mount, page }) => {
  const server = await stubTokens(page, view(TOKEN_SAMPLES.none));
  await mount(<ListMode project={PROJECT} />, route);
  await expect(cell(page, 0).getByTestId(estimateTestIds.none)).toBeVisible();
  const reads = server.reads.length;
  server.setBacklog(
    backlogView([
      { ...row(1, { ...TOKEN_SAMPLES.ownAndSum, own: 60_000, childSum: 90_000 }), revision: 5 },
    ]),
  );

  await cell(page, 0).click();
  await page.getByTestId(estimateTestIds.input).fill('60k');
  await page.getByTestId(estimateTestIds.input).press('Enter');

  await expect.poll(() => server.reads.length).toBeGreaterThan(reads);
  await expect(cell(page, 0).getByTestId(estimateTestIds.sum)).toHaveText('Σ90k');
});

test('tokenProject_saysEstimate_inTheHeadingAndTheKeys', async ({ mount, page }) => {
  await stubTokens(page, view(TOKEN_SAMPLES.own));
  await mount(<ListMode project={PROJECT} />, route);

  await expect(
    page.locator(`[data-testid="${ids.columnHeader}"][data-column="points"]`),
  ).toHaveText('Estimate');
  await page.getByTestId(ids.row).nth(0).focus();
  await page.keyboard.press('?');
  await expect(page.getByTestId(ids.keysDialog)).toContainText('Start typing an estimate');
});

test('tree_showsTokens_readOnly', async ({ mount, page }) => {
  const { rows } = treeRows();
  await stubTokens(page, {
    ...backlogView(rows.map((r) => withTokens(r, TOKEN_SAMPLES.sumOnly))),
    mode: 'tree',
  });
  await mount(<TreeMode project={PROJECT} />, route);

  await expect(
    page.locator(`[data-testid="${ids.columnHeader}"][data-column="points"]`),
  ).toHaveText('Estimate');
  await expect(cell(page, 0).getByTestId(estimateTestIds.sum)).toHaveText('Σ590k');
  const rollup = page.getByTestId(ids.treeRollup).first();
  await expect(rollup.getByTestId(estimateTestIds.sum)).toHaveText('Σ590k');
  await expect(rollup.getByTestId(estimateTestIds.missing)).toHaveText('+1?');
  await cell(page, 0).click();
  await expect(page.getByTestId(estimateTestIds.input)).toHaveCount(0);
});

const treeWith = (checkoutTokens: TokenEstimateDto, mobileTokens: TokenEstimateDto) => {
  const { rows, checkout, mobile } = treeRows();
  return {
    ...backlogView(
      rows.map((r) =>
        withTokens(
          r,
          r.id === checkout.id
            ? checkoutTokens
            : r.id === mobile.id
              ? mobileTokens
              : TOKEN_SAMPLES.sumOnly,
        ),
      ),
    ),
    mode: 'tree' as const,
  };
};

const groupRollup = (page: Page, key: string) =>
  page.locator(`[data-testid="${ids.treeGroup}"][data-key="${key}"]`).getByTestId(ids.treeRollup);

test('treeGroup_withASumWellOverItsOwn_drawsItAmber', async ({ mount, page }) => {
  const over = { ...TOKEN_SAMPLES.ownAndSum, own: 100_000, sumOver: true };
  await stubTokens(page, treeWith(over, TOKEN_SAMPLES.none));
  await mount(<TreeMode project={PROJECT} />, route);

  const rollup = groupRollup(page, 'SHIP-101');
  await expect(rollup).toContainText('3 items · ');
  await expect(rollup.getByTestId(estimateTestIds.own)).toHaveText('100k');
  await expect(rollup.getByTestId(estimateTestIds.sum)).toHaveText('Σ750k');
  await expect(rollup.getByTestId(estimateTestIds.sum)).toHaveClass(/text-caution/);
});

test('treeGroup_withNothingEstimated_showsAQuestionMark', async ({ mount, page }) => {
  await stubTokens(page, treeWith(TOKEN_SAMPLES.sumOnly, TOKEN_SAMPLES.none));
  await mount(<TreeMode project={PROJECT} />, route);

  const rollup = groupRollup(page, 'SHIP-102');
  await expect(rollup).toContainText('1 item · ');
  await expect(rollup.getByTestId(estimateTestIds.none)).toHaveText('?');
  await expect(groupRollup(page, 'SHIP-101').getByTestId(estimateTestIds.mark)).toHaveAttribute(
    'title',
    'Sum of what is under it: 590,000 tokens, plus 1 unestimated',
  );
});
