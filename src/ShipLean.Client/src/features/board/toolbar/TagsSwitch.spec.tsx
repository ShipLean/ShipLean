import { expect, test } from '@playwright/experimental-ct-react';
import type { BoardViewDto } from '@shiplean/core/api/views';
import { BoardHarness } from '../ct/BoardHarness';
import { stubBoard } from '../ct/stubApi';
import { storiesBoard } from '../ct/fixtures';
import { taggedFeatures } from '../ct/taggedBoard';
import { boardTestIds as ids } from '../testIds';

type Level = 'stories' | 'features' | 'epics';
const LEVELS: Level[] = ['stories', 'features', 'epics'];
const TYPE: Record<Level, string> = { stories: 'story', features: 'feature', epics: 'epic' };
const TAGS = 'view:board-tags:b-stories';
const CARDS = 'view:board-cards:b-stories';
const at = (level: Level) => ({ hooksConfig: { route: `/p/SHIP/boards/${level}` } });

// A tagged board at a level: every card is of that level's type, and the type's Tags setting is `setting`.
function boardAt(level: Level, setting: boolean): BoardViewDto {
  const base = taggedFeatures();
  const type = TYPE[level];
  return {
    ...base,
    level,
    lanes: base.lanes.map((lane) => ({
      ...lane,
      cells: lane.cells.map((cell) => ({
        ...cell,
        cards: cell.cards.map((card) => ({ ...card, type: { id: type, name: type } })),
      })),
    })),
    cardFields: [{ ...base.cardFields[1], type, showTags: setting }],
  } as BoardViewDto;
}

async function stubUsage(page: Parameters<typeof stubBoard>[0]) {
  const posts: unknown[] = [];
  await page.route('**/api/projects/p1/usage/board-tags-displayed', (route) => {
    posts.push(route.request().postDataJSON());
    return route.fulfill({ status: 204 });
  });
  return posts;
}

for (const level of LEVELS) {
  test(`TagsSwitch_WhenNeverChosen_ShouldFollowTheBoardSetting_${level}`, async ({
    mount,
    page,
  }) => {
    await stubBoard(page, boardAt(level, true), { level });
    await mount(<BoardHarness level={level} />, at(level));
    await expect(page.getByTestId(ids.displayTags)).toBeChecked();
    await expect(page.getByTestId(ids.cardTag).first()).toBeVisible();
  });

  test(`TagsSwitch_WhenNeverChosenAndTheBoardHidesTags_ShouldBeUntickedAndShowNoTags_${level}`, async ({
    mount,
    page,
  }) => {
    await stubBoard(page, boardAt(level, false), { level });
    await mount(<BoardHarness level={level} />, at(level));
    await expect(page.getByTestId(ids.displayTags)).not.toBeChecked();
    await expect(page.getByTestId(ids.card).first()).toBeVisible();
    await expect(page.getByTestId(ids.cardTag)).toHaveCount(0);
  });

  test(`TagsSwitch_WhenUnticked_ShouldHideTagsAndSaveOff_${level}`, async ({ mount, page }) => {
    const server = await stubBoard(page, boardAt(level, true), { level });
    await mount(<BoardHarness level={level} />, at(level));
    await expect(page.getByTestId(ids.cardTag).first()).toBeVisible();
    const reads = server.reads.length;

    await page.getByTestId(ids.displayTags).click();

    await expect.poll(() => server.preferenceWrites).toEqual([{ key: TAGS, value: 'off' }]);
    await expect(page.getByTestId(ids.cardTag)).toHaveCount(0);
    await expect(page.getByTestId(ids.card).first()).toBeVisible();
    expect(server.reads.length).toBe(reads);
  });

  test(`TagsSwitch_WhenTicked_ShouldShowTagsTheBoardHides_${level}`, async ({ mount, page }) => {
    const server = await stubBoard(page, boardAt(level, false), { level });
    await mount(<BoardHarness level={level} />, at(level));
    await expect(page.getByTestId(ids.card).first()).toBeVisible();
    await expect(page.getByTestId(ids.cardTag)).toHaveCount(0);

    await page.getByTestId(ids.displayTags).click();

    await expect.poll(() => server.preferenceWrites).toEqual([{ key: TAGS, value: 'on' }]);
    await expect(page.getByTestId(ids.cardTag).first()).toBeVisible();
  });

  test(`TagsSwitch_WhenTheSaveIsRefused_ShouldGoBack_${level}`, async ({ mount, page }) => {
    await stubBoard(page, boardAt(level, true), { level });
    await page.route('**/api/me/preferences/*', (route) =>
      route.request().method() === 'PUT'
        ? route.fulfill({ status: 500 })
        : route.fulfill({ status: 204 }),
    );
    await mount(<BoardHarness level={level} />, at(level));
    await expect(page.getByTestId(ids.cardTag).first()).toBeVisible();

    await page.getByTestId(ids.displayTags).click();

    await expect(page.getByTestId(ids.displayTags)).toBeChecked();
    await expect(page.getByTestId(ids.cardTag).first()).toBeVisible();
  });

  test(`TagsSwitch_WhenCompact_ShouldBeGreyedOutAndSayWhy_${level}`, async ({ mount, page }) => {
    await stubBoard(page, boardAt(level, true), { level, preferences: { [CARDS]: 'compact' } });
    await mount(<BoardHarness level={level} />, at(level));
    const box = page.getByTestId(ids.displayTags);
    await expect(box).toBeDisabled();
    await expect(box).toBeChecked();
    await expect(page.locator('label', { has: box })).toHaveCSS('opacity', '0.6');
    await expect(page.locator('label', { has: box })).toHaveAttribute(
      'title',
      'Compact cards don’t show tags. Switch to Full cards.',
    );
  });

  test(`TagsSwitch_WhenUsed_ShouldReportIt_${level}`, async ({ mount, page }) => {
    await stubBoard(page, boardAt(level, true), { level });
    const posts = await stubUsage(page);
    await mount(<BoardHarness level={level} />, at(level));

    await page.getByTestId(ids.displayTags).click();

    await expect.poll(() => posts).toEqual([{ level, shown: false }]);
  });
}

// A Stories board where Stories hide tags and Bugs show them: each card follows its type until the box is used (D12).
test('TagsSwitch_WhenTypesDisagree_ShouldBeTickedAndEachCardFollowItsTypeUntilUsed', async ({
  mount,
  page,
}) => {
  const base = boardAt('stories', true);
  const field = base.cardFields[0];
  const tagged = (name: string) => [{ name, colour: null }];
  let index = 0;
  const view: BoardViewDto = {
    ...base,
    lanes: base.lanes.map((lane) => ({
      ...lane,
      cells: lane.cells.map((cell) => ({
        ...cell,
        cards: cell.cards.map((one) => {
          index += 1;
          if (index > 2) return one;
          return index === 1
            ? { ...one, type: { id: 'story', name: 'User Story' }, tags: tagged('alpha') }
            : { ...one, type: { id: 'bug', name: 'Bug' }, tags: tagged('beta') };
        }),
      })),
    })),
    cardFields: [
      { ...field, type: 'story', showTags: false },
      { ...field, type: 'bug', showTags: true },
    ],
  };
  const story = view.lanes[0].cells.flatMap((cell) => cell.cards)[0];
  const bug = view.lanes[0].cells.flatMap((cell) => cell.cards)[1];
  await stubBoard(page, view);
  await mount(<BoardHarness />, at('stories'));
  const tagsOf = (key: string) =>
    page
      .getByTestId(ids.card)
      .filter({ has: page.getByTestId(ids.cardKey).filter({ hasText: key }) })
      .getByTestId(ids.cardTag);

  await expect(page.getByTestId(ids.displayTags)).toBeChecked();
  await expect(tagsOf(bug.key)).toHaveCount(1);
  await expect(tagsOf(story.key)).toHaveCount(0);

  await page.getByTestId(ids.displayTags).click();
  await expect(page.getByTestId(ids.displayTags)).not.toBeChecked();
  await expect(tagsOf(bug.key)).toHaveCount(0);
  await expect(tagsOf(story.key)).toHaveCount(0);

  await page.getByTestId(ids.displayTags).click();
  await expect(page.getByTestId(ids.displayTags)).toBeChecked();
  await expect(tagsOf(bug.key)).toHaveCount(1);
  await expect(tagsOf(story.key)).toHaveCount(1);
});

test('TagsSwitch_WhenBesideSwimlanes_ShouldTickInTheAccentAndReadInFullInk', async ({
  mount,
  page,
}) => {
  await stubBoard(page, storiesBoard());
  await mount(<BoardHarness />, at('stories'));
  const tags = page.getByTestId(ids.displayTags);
  const lanes = page.getByTestId(ids.lanesToggle);
  await expect(tags).toBeVisible();
  await expect(lanes).toBeVisible();

  const accent = await page.evaluate(() => {
    const probe = document.createElement('span');
    probe.style.color = 'var(--color-signal)';
    document.body.appendChild(probe);
    return getComputedStyle(probe).color;
  });
  const read = (id: typeof tags) =>
    id.evaluate((el) => ({
      accent: getComputedStyle(el).accentColor,
      ink: getComputedStyle(el.closest('label')!).color,
    }));
  const [tagsLook, lanesLook] = [await read(tags), await read(lanes)];
  expect(tagsLook.accent).toBe(accent);
  expect(lanesLook.accent).toBe(accent);
  expect(lanesLook.ink).toBe(tagsLook.ink);
});
