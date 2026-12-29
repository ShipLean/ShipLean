import { expect, test } from '@playwright/experimental-ct-react';
import { componentTestIds } from '../../../components/testIds';
import type { TokenEstimateDto } from '@shiplean/core/api/estimates';
import type { CardDto } from '@shiplean/core/api/views';
import { TOKEN_SAMPLES, withTokens } from '../../../components/estimate/ct/tokenSamples';
import { estimateTestIds } from '../../../components/estimate/testIds';
import { card, PROJECT, SETTINGS, TOM } from '../ct/fixtures';
import { boardTestIds as ids } from '../testIds';
import { Card } from './Card';

const AMBER = 'rgb(183, 112, 27)';
const route = { hooksConfig: { route: '/p/SHIP/boards/features' } };
const feature = { id: 'feature', name: 'Feature' } as const;

const drawn = (tokens: TokenEstimateDto, overrides: Partial<CardDto> = {}, compact = false) => (
  <Card
    card={withTokens(card({ key: 'SHIP-103', assignee: TOM, ...overrides }), tokens)}
    projectKey={PROJECT.key}
    level={overrides.type?.id === 'feature' ? 'features' : 'stories'}
    compact={compact}
    settings={SETTINGS}
    inDone={false}
  />
);

test('TokenCard_WhenOwnEstimate_ShouldShowTheMarkInThePillsPlace', async ({ mount, page }) => {
  await mount(drawn(TOKEN_SAMPLES.own), route);

  await expect(page.getByTestId(estimateTestIds.own)).toHaveText('600k');
  await expect(page.getByTestId(ids.cardPoints)).toHaveCount(0);
  const mark = (await page.getByTestId(estimateTestIds.mark).boundingBox())!;
  const box = (await page.getByTestId(ids.card).boundingBox())!;
  // At the right edge of the header row, where the pill was.
  expect(box.x + box.width - (mark.x + mark.width)).toBeLessThanOrEqual(10);
});

test('TokenCard_WhenSumIsOver_ShouldShowAnAmberSumBesideTheOwn', async ({ mount, page }) => {
  await mount(drawn({ ...TOKEN_SAMPLES.ownAndSum, sumOver: true }, { type: feature }), route);

  await expect(page.getByTestId(estimateTestIds.own)).toHaveText('600k');
  await expect(page.getByTestId(estimateTestIds.sum)).toHaveText('Σ750k');
  await expect(page.getByTestId(estimateTestIds.sum)).toHaveCSS('color', AMBER);
  await expect(page.getByTestId(ids.cardPoints)).toHaveCount(0);
  await expect(page.getByTestId(ids.cardChildPoints)).toHaveCount(0);
});

test('TokenCard_WhenOnlyASum_ShouldShowItWithTheUnestimatedCount', async ({ mount, page }) => {
  await mount(drawn(TOKEN_SAMPLES.sumOnly, { type: feature }), route);

  await expect(page.getByTestId(estimateTestIds.mark)).toHaveText('Σ590k+1?');
  await expect(page.getByTestId(estimateTestIds.missing)).toHaveCSS('color', AMBER);
});

test('TokenCard_WhenNotEstimated_ShouldShowAQuestionMark', async ({ mount, page }) => {
  await mount(drawn(TOKEN_SAMPLES.none, { type: feature }), route);

  await expect(page.getByTestId(estimateTestIds.none)).toHaveText('?');
});

test('TokenCard_WhenCompact_ShouldShowTheMark', async ({ mount, page }) => {
  await mount(drawn(TOKEN_SAMPLES.own, {}, true), route);

  await expect(page.getByTestId(estimateTestIds.own)).toHaveText('600k');
  await expect(page.getByTestId(ids.cardPoints)).toHaveCount(0);
});

test('TokenCard_WhenStoryIsOver100k_ShouldNotBeAmberForSize', async ({ mount, page }) => {
  await mount(drawn(TOKEN_SAMPLES.largeTask), route);

  await expect(page.getByTestId(estimateTestIds.own)).toHaveText('120k');
  await expect(page.getByTestId(estimateTestIds.own)).not.toHaveCSS('color', AMBER);
});

test('TokenCard_WhenTheCardIsNarrow_ShouldKeepTheMarkAndAvatarInside', async ({ mount, page }) => {
  await mount(
    <div style={{ width: 180 }}>
      {drawn(
        { own: 123_000_000, childSum: 456_000_000, left: 0, unestimated: 0, sumOver: true },
        { key: 'SHIP-12345', type: feature, health: 'atRisk' },
        true,
      )}
    </div>,
    route,
  );

  await expect(page.getByTestId(estimateTestIds.mark)).toBeVisible();
  const overflow = await page
    .getByTestId(ids.card)
    .evaluate((element) => element.scrollWidth - element.clientWidth);
  expect(overflow).toBeLessThanOrEqual(0);
});

test('TokenCard_WhenOnlyTheAvatarWouldWrap_ShouldTakeTheMarkWithIt', async ({ mount, page }) => {
  await mount(
    <div style={{ width: 600 }}>
      {drawn(TOKEN_SAMPLES.sumOnly, { type: feature, health: 'atRisk' }, true)}
    </div>,
    route,
  );
  const element = page.getByTestId(ids.card);
  const mark = page.getByTestId(estimateTestIds.mark);
  const avatar = page.getByTestId(componentTestIds.avatar);
  const before = (await element.boundingBox())!;
  const health = (await page.getByTestId(ids.cardHealth).boundingBox())!;
  const markWidth = (await mark.boundingBox())!.width;
  const avatarWidth = (await avatar.boundingBox())!.width;
  // 4px short of what one line needs (two 6px gaps, 9px of padding and border): the avatar no longer fits.
  const oneLine = health.x + health.width - before.x + 6 + markWidth + 6 + avatarWidth + 9;
  await element.evaluate((node, width) => (node.style.width = `${width}px`), oneLine - 4);

  const card = (await element.boundingBox())!;
  const markBox = (await mark.boundingBox())!;
  const avatarBox = (await avatar.boundingBox())!;
  // Wrapped under the key, on one line, at the right edge.
  expect(markBox.y).toBeGreaterThan(health.y + health.height - 1);
  expect(
    Math.abs(avatarBox.y + avatarBox.height / 2 - (markBox.y + markBox.height / 2)),
  ).toBeLessThanOrEqual(2);
  expect(card.x + card.width - (avatarBox.x + avatarBox.width)).toBeLessThanOrEqual(10);
});
