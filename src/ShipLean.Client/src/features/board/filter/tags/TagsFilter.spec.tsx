import { expect, test } from '@playwright/experimental-ct-react';
import type { Locator, Page } from 'playwright';
import type { BoardViewDto } from '@shiplean/core/api/views';
import { BoardHarness } from '../../ct/BoardHarness';
import { stubBoard } from '../../ct/stubApi';
import { filteredByTags, taggedFeatures } from '../../ct/taggedBoard';
import { boardTestIds as ids } from '../../testIds';

const features = { hooksConfig: { route: '/p/SHIP/boards/features' } };
const serve = (page: Page, view: BoardViewDto = taggedFeatures()) =>
  stubBoard(page, (search) => filteredByTags(view, search), { level: 'features' });

// The tag's row: its label holds the name and the count, nothing else.
const row = (page: Page, name: string): Locator =>
  page
    .getByTestId(ids.tagsOption)
    .filter({ hasText: new RegExp(`^${name.replace(/[.*+?^${}()|[\]\\/]/g, '\\$&')}\\d+$`) });

async function openMenu(page: Page) {
  await page.getByTestId(ids.filterToggle).click();
  await page.getByTestId(ids.tagsOpen).click();
  await expect(page.getByTestId(ids.tagsMenu)).toBeVisible();
}

// The usage reports the menu sends, as the URL's last segment and the body.
async function recordUsage(page: Page) {
  const sent: { report: string; body: unknown }[] = [];
  await page.route('**/api/projects/p1/usage/*', (route) => {
    sent.push({
      report: route.request().url().split('/').at(-1) ?? '',
      body: route.request().postDataJSON(),
    });
    return route.fulfill({ status: 204 });
  });
  return sent;
}

test('TagsFilter_WhenTwoTagsPicked_ShouldAskTheServerForAny', async ({ mount, page }) => {
  const server = await serve(page);
  await mount(<BoardHarness level="features" />, features);
  await openMenu(page);
  await expect(page.getByTestId(ids.tagsOpen)).toHaveText('Tags ▾');

  await row(page, 'design').click();
  await row(page, 'mobile').click();

  await expect.poll(() => server.reads.at(-1)).toBe('?tag=design&tag=mobile');
  await expect(page.getByTestId(ids.tagsOpen)).toHaveText('Tags: design +1 ▾');
  await expect(page.getByTestId(ids.tagsMenu)).toBeVisible();
  await expect(page.getByTestId(ids.tagsCount)).toHaveText('6 of 16 cards');
  await expect(page.getByTestId(ids.tagsMatch).filter({ hasText: 'Any' })).toHaveAttribute(
    'aria-pressed',
    'true',
  );
});

test('TagsFilter_WhenAllChosen_ShouldSendMatchAllAndDropNoTags', async ({ mount, page }) => {
  const server = await serve(page);
  await mount(<BoardHarness level="features" />, features);
  await openMenu(page);
  await page.getByTestId(ids.tagsUntagged).click();
  await row(page, 'design').click();
  await row(page, 'mobile').click();
  await expect.poll(() => server.reads.at(-1)).toBe('?tag=design&tag=mobile&untagged=true');
  await expect(page.getByTestId(ids.tagsOpen)).toHaveText('Tags: No tags +2 ▾');

  await page.getByTestId(ids.tagsMatch).filter({ hasText: 'All' }).click();

  await expect.poll(() => server.reads.at(-1)).toBe('?tag=design&tag=mobile&match=all');
  await expect(page.getByTestId(ids.tagsOpen)).toHaveText('Tags: design +1 ▾');
  await expect(page.getByTestId(ids.tagsUntagged).locator('input')).toBeDisabled();
  await expect(page.getByTestId(ids.tagsUntagged).locator('input')).not.toBeChecked();
});

test('TagsFilter_WhenAllChosenBeforeAnyTag_ShouldStayOnAll', async ({ mount, page }) => {
  const server = await serve(page);
  await mount(<BoardHarness level="features" />, features);
  await openMenu(page);

  await page.getByTestId(ids.tagsMatch).filter({ hasText: 'All' }).click();
  await row(page, 'design').click();
  await row(page, 'mobile').click();

  await expect.poll(() => server.reads.at(-1)).toBe('?tag=design&tag=mobile&match=all');
  await expect(page.getByTestId(ids.tagsMatch).filter({ hasText: 'All' })).toHaveAttribute(
    'aria-pressed',
    'true',
  );
});

test('TagsFilter_WhenATagIsFound_ShouldShowItsGroupOpen', async ({ mount, page }) => {
  await serve(page);
  await mount(<BoardHarness level="features" />, features);
  await openMenu(page);
  await expect(page.getByTestId(ids.tagsGroup)).toHaveText(/▸ branch: tags\s*7/);
  await expect(row(page, 'branch:feat/1626-mobile-design-gaps')).toHaveCount(0);
  await expect(page.getByTestId(ids.tagsUntagged)).toBeVisible();

  await page.getByTestId(ids.tagsFind).fill('1626');

  await expect(page.getByTestId(ids.tagsGroup)).toHaveText(/▾ branch: tags\s*1/);
  await expect(row(page, 'branch:feat/1626-mobile-design-gaps')).toBeVisible();
  await expect(page.getByTestId(ids.tagsUntagged)).toHaveCount(0);
});

test('TagsFilter_WhenNothingIsFound_ShouldSaySo', async ({ mount, page }) => {
  await serve(page);
  await mount(<BoardHarness level="features" />, features);
  await openMenu(page);

  await page.getByTestId(ids.tagsFind).fill('payments');

  await expect(page.getByTestId(ids.tagsEmpty)).toHaveText(
    'No tag on this board matches “payments”.',
  );
  await expect(page.getByTestId(ids.tagsUntagged)).toHaveCount(0);
});

test.describe('TagsFilter_WhenTheBoardHasNoTags_ShouldSaySoOnEachLevel', () => {
  const levels = [
    {
      level: 'features',
      text: 'No Feature on this board has a tag yet. Add tags on the Feature itself.',
    },
    { level: 'epics', text: 'No Epic on this board has a tag yet. Add tags on the Epic itself.' },
    { level: 'stories', text: 'No card on this board has a tag yet. Add tags on the item itself.' },
  ] as const;
  for (const { level, text } of levels) {
    test(level, async ({ mount, page }) => {
      const view = { ...taggedFeatures(), level, tags: [], untaggedCount: 16 };
      await stubBoard(page, view, { level });
      await mount(<BoardHarness level={level} />, {
        hooksConfig: { route: `/p/SHIP/boards/${level}` },
      });
      await openMenu(page);

      await expect(page.getByTestId(ids.tagsEmpty)).toHaveText(text);
      await expect(page.getByTestId(ids.tagsFind)).toHaveCount(0);
      await expect(page.getByTestId(ids.tagsClear)).toHaveCount(0);
    });
  }
});

test('TagsFilter_WhenAPickedTagIsGone_ShouldStillOfferToRemoveIt', async ({ mount, page }) => {
  const server = await serve(page);
  await mount(<BoardHarness level="features" />, features);
  await openMenu(page);
  await row(page, 'voice').click();
  await expect.poll(() => server.reads.at(-1)).toBe('?tag=voice');

  const base = taggedFeatures();
  server.setBoard(
    filteredByTags(
      { ...base, tags: base.tags.filter((tag) => tag.name !== 'voice') },
      new URLSearchParams('tag=voice'),
    ),
  );
  // The click is outside the menu, which closes it.
  await page.getByTestId('harness-refetch').click();
  await expect(page.getByTestId(ids.tagsMenu)).toHaveCount(0);
  await page.getByTestId(ids.tagsOpen).click();

  const gone = page.getByTestId(ids.tagsOption).filter({ hasText: /^voice0$/ });
  await expect(gone).toBeVisible();
  await expect(gone.locator('input')).toBeChecked();
  await gone.click();
  await expect.poll(() => server.reads.at(-1)).toBe('');
  await expect(gone).toHaveCount(0);
});

test('TagsFilter_WhenEscapePressed_ShouldCloseAndReturnTheFocus', async ({ mount, page }) => {
  await serve(page);
  await mount(<BoardHarness level="features" />, features);
  await openMenu(page);
  await page.getByTestId(ids.tagsFind).focus();

  await page.keyboard.press('Escape');

  await expect(page.getByTestId(ids.tagsMenu)).toHaveCount(0);
  await expect(page.getByTestId(ids.tagsOpen)).toBeFocused();
});

test('TagsFilter_WhenClickedOutside_ShouldClose', async ({ mount, page }) => {
  await serve(page);
  await mount(<BoardHarness level="features" />, features);
  await openMenu(page);
  await page.getByTestId(ids.tagsFind).click();
  await expect(page.getByTestId(ids.tagsMenu)).toBeVisible();

  await page.getByTestId(ids.columnCount).last().click();

  await expect(page.getByTestId(ids.tagsMenu)).toHaveCount(0);
});

test('TagsFilter_WhenTagsCleared_ShouldKeepTheOtherFilters', async ({ mount, page }) => {
  const server = await serve(page);
  await mount(<BoardHarness level="features" />, features);
  await openMenu(page);
  await page.getByTestId(ids.filterHealth).selectOption('atRisk');
  await expect.poll(() => server.reads.at(-1)).toBe('?health=atRisk');
  await row(page, 'design').click();
  await row(page, 'mobile').click();
  await page.getByTestId(ids.tagsMatch).filter({ hasText: 'All' }).click();
  await expect
    .poll(() => server.reads.at(-1))
    .toBe('?health=atRisk&tag=design&tag=mobile&match=all');

  await page.getByTestId(ids.tagsClear).click();

  await expect.poll(() => server.reads.at(-1)).toBe('?health=atRisk');
  await expect(page.getByTestId(ids.filterHealth)).toHaveValue('atRisk');
  await expect(page.getByTestId(ids.tagsMatch).filter({ hasText: 'All' })).toHaveAttribute(
    'aria-pressed',
    'true',
  );
  await expect(page.getByTestId(ids.tagsOpen)).toHaveText('Tags ▾');
  await expect(page.getByTestId(ids.tagsClear)).toBeDisabled();
  // The button that disabled itself hands the focus to Find a tag.
  await expect(page.getByTestId(ids.tagsFind)).toBeFocused();
});

test('TagsFilter_WhenTwoTagsAreTurnedOnAndOneOff_ShouldReportOnce', async ({ mount, page }) => {
  const server = await serve(page);
  const sent = await recordUsage(page);
  await mount(<BoardHarness level="features" />, features);
  await openMenu(page);

  await row(page, 'design').click();
  await row(page, 'mobile').click();
  await row(page, 'design').click();
  await expect.poll(() => server.reads.at(-1)).toBe('?tag=mobile');

  await expect
    .poll(() => sent.filter((one) => one.report === 'board-tag-filtered'))
    .toEqual([{ report: 'board-tag-filtered', body: { level: 'features', from: 'menu' } }]);
});

test('TagsFilter_WhenOneTagAndOneCard_ShouldSaySingular', async ({ mount, page }) => {
  const base = taggedFeatures();
  const view = {
    ...base,
    tags: [{ name: 'solo', count: 1 }],
    untaggedCount: 0,
    columns: base.columns.map((column, at) => ({
      ...column,
      count: at === 0 ? 1 : 0,
      hiddenCount: at === 0 ? 1 : 0,
    })),
  };
  await stubBoard(page, view, { level: 'features' });
  await mount(<BoardHarness level="features" />, features);
  await openMenu(page);
  await expect(page.getByTestId(ids.tagsCount)).toHaveText('1 tag on this board');

  await row(page, 'solo').click();
  await expect(page.getByTestId(ids.tagsCount)).toHaveText('0 of 1 card');
});

test('TagsFilter_ButtonCaret_ShouldBeHiddenFromScreenReaders', async ({ mount, page }) => {
  await serve(page);
  await mount(<BoardHarness level="features" />, features);
  await page.getByTestId(ids.filterToggle).click();
  await expect(page.getByTestId(ids.tagsOpen).locator('[aria-hidden="true"]')).toHaveText('▾');
});

test('TagsFilter_WhenThePageScrollsOrTheWindowIsSmall_ShouldStayUnderItsButtonInsideTheWindow', async ({
  mount,
  page,
}) => {
  await page.setViewportSize({ width: 901, height: 600 });
  await serve(page);
  await mount(<BoardHarness level="features" />, features);
  await openMenu(page);
  const gap = () =>
    page.evaluate(() => {
      const button = document.querySelector('[data-testid="board-tags-open"]')!;
      const panel = document.querySelector('[data-testid="board-tags-menu"]')!.parentElement!;
      const box = panel.getBoundingClientRect();
      return {
        below: Math.round(box.top - button.getBoundingClientRect().bottom),
        inside: box.left >= 0 && box.right <= window.innerWidth && box.bottom <= window.innerHeight,
      };
    });
  await expect.poll(gap).toEqual({ below: 4, inside: true });

  await page.evaluate(() => window.scrollTo(0, 40));
  await expect.poll(() => page.evaluate(() => window.scrollY)).toBe(40);
  await expect.poll(gap).toEqual({ below: 4, inside: true });
});

test('TagsFilter_WhenThePickedTagAddsANote_ShouldFollowTheButtonDown', async ({ mount, page }) => {
  await page.setViewportSize({ width: 1024, height: 800 });
  await serve(page);
  await mount(
    <div style={{ width: 860 }}>
      <BoardHarness level="features" />
    </div>,
    features,
  );
  await openMenu(page);
  const button = page.getByTestId(ids.tagsOpen);
  const top = (await button.boundingBox())!.y;
  await row(page, 'design').click();
  // The note wraps a toolbar this narrow and moves the button down.
  await expect(button).toHaveText('Tags: design ▾');
  await expect.poll(async () => (await button.boundingBox())!.y).toBeGreaterThan(top);
  await expect
    .poll(() =>
      page.evaluate(() => {
        const button = document.querySelector('[data-testid="board-tags-open"]')!;
        const panel = document.querySelector('[data-testid="board-tags-menu"]')!.parentElement!;
        return Math.round(
          panel.getBoundingClientRect().top - button.getBoundingClientRect().bottom,
        );
      }),
    )
    .toBe(4);
});

test('TagsFilter_WhenTheWindowIsLow_ShouldKeepFindAndTheFootInView', async ({ mount, page }) => {
  await page.setViewportSize({ width: 1280, height: 400 });
  await serve(page);
  await mount(<BoardHarness level="features" />, features);
  await openMenu(page);
  for (const id of [ids.tagsFind, ids.tagsCount, ids.tagsClear]) {
    const box = (await page.getByTestId(id).boundingBox())!;
    expect(box.y).toBeGreaterThanOrEqual(0);
    expect(box.y + box.height).toBeLessThanOrEqual(400);
  }
  const list = await page.getByTestId(ids.tagsUntagged).evaluate((one) => {
    const el = one.parentElement!;
    return el.scrollHeight > el.clientHeight;
  });
  expect(list).toBe(true);
});

test('TagsFilter_WhenTheFirstTagIsVeryLong_ShouldCutItAndKeepTheRestOfTheButton', async ({
  mount,
  page,
}) => {
  const long = `long-${'x'.repeat(95)}`;
  const base = taggedFeatures();
  await stubBoard(
    page,
    { ...base, tags: [{ name: long, count: 1 }, ...base.tags] },
    { level: 'features' },
  );
  await mount(<BoardHarness level="features" />, features);
  await openMenu(page);
  await row(page, long).click();
  await row(page, 'design').click();
  const button = page.getByTestId(ids.tagsOpen);
  await expect(button).toHaveAttribute('title', `Tags: ${long} +1`);
  await expect(button).toContainText('+1');
  await expect(button.locator('[aria-hidden="true"]')).toBeVisible();
  const width = (await button.boundingBox())!.width;
  expect(width).toBeLessThan(300);
});

test('TagsFilter_Panel_ShouldNotClaimADialogAndShouldHideTheGroupArrow', async ({
  mount,
  page,
}) => {
  await serve(page);
  await mount(<BoardHarness level="features" />, features);
  await openMenu(page);
  await expect(page.getByTestId(ids.tagsOpen)).not.toHaveAttribute('aria-haspopup', /.*/);
  await expect(page.getByTestId(ids.tagsGroup).locator('[aria-hidden="true"]')).toHaveText('▸');
});

test('TagsFilter_WhenTheBoardHasNoTags_ShouldUseTheControlTextSize', async ({ mount, page }) => {
  await stubBoard(
    page,
    { ...taggedFeatures(), tags: [], untaggedCount: 16 },
    { level: 'features' },
  );
  await mount(<BoardHarness level="features" />, features);
  await openMenu(page);
  await expect(page.getByTestId(ids.tagsEmpty)).toHaveCSS('font-size', '12px');
});

test('TagsFilter_WhenTheNameFitsTheButton_ShouldSetNoTitleThatRepeatsIt', async ({
  mount,
  page,
}) => {
  await stubBoard(page, (search) => filteredByTags(taggedFeatures(), search), {
    level: 'features',
  });
  await mount(<BoardHarness level="features" />, features);
  await openMenu(page);
  await row(page, 'design').click();
  const button = page.getByTestId(ids.tagsOpen);
  await expect(button).toContainText('Tags: design');
  await expect(button).not.toHaveAttribute('title', /.*/);
});

test('TagsFilter_WhenTwoTagsAreClickedBeforeTheBoardAnswers_ShouldKeepBothAndReportOnce', async ({
  mount,
  page,
}) => {
  const server = await serve(page);
  const sent = await recordUsage(page);
  await mount(<BoardHarness level="features" />, features);
  await openMenu(page);
  const answer = server.pauseReads();

  await row(page, 'design').click();
  await row(page, 'mobile').click();
  answer();

  await expect.poll(() => server.reads.at(-1)).toBe('?tag=design&tag=mobile');
  await expect(page.getByTestId(ids.tagsOpen)).toContainText('Tags: design +1');
  expect(sent.filter((one) => one.report === 'board-tag-filtered')).toHaveLength(1);
});

test('TagsFilter_WhenTheNoteWrapsTheToolbarWithTheMenuOpen_ShouldFollowTheButton', async ({
  mount,
  page,
}) => {
  await page.setViewportSize({ width: 1024, height: 800 });
  await serve(page);
  // A board narrower than the window (the side navigation takes room), so the note wraps the toolbar.
  await mount(
    <div style={{ width: 860 }}>
      <BoardHarness level="features" />
    </div>,
    features,
  );
  await openMenu(page);
  const button = page.getByTestId(ids.tagsOpen);
  const gap = async () =>
    (await page.getByTestId(ids.tagsMenu).boundingBox())!.y - (await button.boundingBox())!.y;
  const before = await gap();
  const top = (await button.boundingBox())!.y;

  await row(page, 'design').click();
  await expect(page.getByTestId(ids.filterNote)).toBeVisible();
  await row(page, 'mobile').click();

  // The note wrapped the toolbar, so the button moved down; the menu moved with it.
  expect((await button.boundingBox())!.y).toBeGreaterThan(top);
  expect(await gap()).toBe(before);
});
