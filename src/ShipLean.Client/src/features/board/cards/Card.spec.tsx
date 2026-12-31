import { expect, test } from '@playwright/experimental-ct-react';
import type { CardDto } from '@shiplean/core/api/views';
import { componentTestIds } from '../../../components/testIds';
import { boardTestIds as ids } from '../testIds';
import { Card } from './Card';
import { itemPeekTestIds } from '../../itemPeek/testIds';
import { LocationProbe } from '../ct/LocationProbe';
import { card, PROJECT, SETTINGS, TOM } from '../ct/fixtures';
import { stubSprintsOff } from '../../shell/shellFixtures';

const route = { hooksConfig: { route: '/p/SHIP/boards/stories' } };
const withBugs = {
  ...SETTINGS,
  annotations: { ...SETTINGS.annotations, tasks: false, bugs: true },
};
const feature: Partial<CardDto> & { key: string } = {
  type: { id: 'feature', name: 'Feature' },
  key: 'SHIP-103',
  title: 'Mobile sign-in',
  points: 20,
  childPoints: 26,
  sumWarn: true,
  assignee: TOM,
  parent: {
    id: 'e1',
    key: 'SHIP-90',
    type: { id: 'epic', name: 'Epic' },
    title: 'Onboarding',
  },
  rollups: [
    { type: 'story', open: 2, closed: 3, inCurrentSprint: 0, inOtherSprint: 0, inProgress: 0 },
    { type: 'bug', open: 0, closed: 1, inCurrentSprint: 0, inOtherSprint: 0, inProgress: 0 },
    { type: 'task', open: 4, closed: 4, inCurrentSprint: 0, inOtherSprint: 0, inProgress: 0 },
  ],
};

test('Card_WhenFull_ShouldShowKeyPointsTitleParentTagsAndAssignee', async ({ mount, page }) => {
  const story = card({
    key: 'SHIP-158',
    title: 'Saved filters',
    points: 5,
    assignee: TOM,
    parent: {
      id: 'f1',
      key: 'SHIP-103',
      type: { id: 'feature', name: 'Feature' },
      title: 'Mobile',
    },
    tags: [
      { name: 'Payments', colour: 'info' },
      { name: 'misc', colour: null },
    ],
    rollups: [
      { type: 'task', open: 2, closed: 2, inCurrentSprint: 0, inOtherSprint: 0, inProgress: 0 },
    ],
  });
  await mount(
    <Card
      card={story}
      projectKey={PROJECT.key}
      level="stories"
      compact={false}
      settings={SETTINGS}
      inDone={false}
    />,
    route,
  );

  await expect(page.getByTestId(ids.cardKey)).toHaveText('SHIP-158');
  await expect(page.getByTestId(ids.cardPoints)).toHaveText('5');
  await expect(page.getByTestId(ids.cardTitle)).toHaveText('Saved filters');
  await expect(page.getByTestId(ids.cardTitle)).toHaveAttribute('href', '/p/SHIP/items/SHIP-158');
  await expect(page.getByTestId(ids.cardParent)).toContainText('SHIP-103 Mobile');
  await expect(page.getByTestId(ids.cardTag)).toHaveText(['Payments', 'misc']);
  await expect(page.getByTestId(ids.cardTag).nth(0)).toHaveAttribute('data-colour', 'info');
  await expect(page.getByTestId(ids.cardRollup)).toHaveText('T2/4');
  await expect(page.getByTestId(componentTestIds.avatar)).toHaveAttribute('data-variant', 'person');
});

test('Card_WhenUnestimatedAndUnassigned_ShouldWarnQuestionMarkAndDashedAvatar', async ({
  mount,
  page,
}) => {
  await mount(
    <Card
      card={card({ key: 'SHIP-1', points: null })}
      projectKey="SHIP"
      level="stories"
      compact={false}
      settings={SETTINGS}
      inDone={false}
    />,
    route,
  );
  await expect(page.getByTestId(ids.cardPoints)).toHaveText('?');
  await expect(page.getByTestId(ids.cardPoints)).toHaveAttribute('data-unestimated', 'true');
  await expect(page.getByTestId(componentTestIds.avatar)).toHaveAttribute('data-variant', 'none');
});

test('Card_WhenCompact_ShouldDropParentTagsAndRollupsOnStories', async ({ mount, page }) => {
  const story = card({
    key: 'SHIP-158',
    assignee: TOM,
    parent: {
      id: 'f1',
      key: 'SHIP-103',
      type: { id: 'feature', name: 'Feature' },
      title: 'Mobile',
    },
    tags: [{ name: 'Payments', colour: 'info' }],
    rollups: [
      { type: 'task', open: 2, closed: 2, inCurrentSprint: 0, inOtherSprint: 0, inProgress: 0 },
    ],
  });
  await mount(
    <Card
      card={story}
      projectKey="SHIP"
      level="stories"
      compact
      settings={SETTINGS}
      inDone={false}
    />,
    route,
  );
  await expect(page.getByTestId(ids.card)).toHaveAttribute('data-compact', 'true');
  await expect(page.getByTestId(ids.cardKey)).toBeVisible();
  await expect(page.getByTestId(ids.cardPoints)).toBeVisible();
  await expect(page.getByTestId(ids.cardAssignee)).toBeVisible();
  await expect(page.getByTestId(ids.cardParent)).toHaveCount(0);
  await expect(page.getByTestId(ids.cardTag)).toHaveCount(0);
  await expect(page.getByTestId(ids.cardRollup)).toHaveCount(0);
});

test('Card_WhenFeature_ShouldShowSumParentLineAndRollupsPerAnnotation', async ({ mount, page }) => {
  await mount(
    <Card
      card={card(feature)}
      projectKey="SHIP"
      level="features"
      compact={false}
      settings={withBugs}
      inDone={false}
    />,
    route,
  );
  await expect(page.getByTestId(ids.cardPoints)).toHaveText('20');
  await expect(page.getByTestId(ids.cardChildPoints)).toHaveText('Σ26');
  await expect(page.getByTestId(ids.cardChildPoints)).toHaveAttribute('data-warn', 'true');
  await expect(page.getByTestId(ids.cardParent)).toContainText('SHIP-90 Onboarding');
  // Tasks are off in the annotations, so the card's task roll-up is left out.
  const rollups = page.getByTestId(ids.cardRollup);
  await expect(rollups).toHaveText(['S3/5', 'B1/1']);
  await expect(rollups.nth(0)).toHaveAttribute('data-complete', 'false');
  await expect(rollups.nth(1)).toHaveAttribute('data-complete', 'true');
});

test('Card_WhenCompactFeature_ShouldKeepRollupsButDropParent', async ({ mount, page }) => {
  await mount(
    <Card
      card={card(feature)}
      projectKey="SHIP"
      level="features"
      compact
      settings={withBugs}
      inDone={false}
    />,
    route,
  );
  await expect(page.getByTestId(ids.cardRollup)).toHaveCount(2);
  await expect(page.getByTestId(ids.cardParent)).toHaveCount(0);
});

test('Card_WhenStyleRuleMatches_ShouldTintFromItsColourAndBoldTheTitle', async ({
  mount,
  page,
}) => {
  await mount(
    <Card
      card={card({ key: 'SHIP-9', styleRuleId: 'rule-blocked' })}
      projectKey="SHIP"
      level="stories"
      compact={false}
      settings={SETTINGS}
      inDone={false}
    />,
    route,
  );
  const element = page.getByTestId(ids.card);
  await expect(element).toHaveAttribute('data-rule', 'rule-blocked');
  await expect(element).toHaveCSS('box-shadow', /inset/);
  await expect(page.getByTestId(ids.cardTitle)).toHaveCSS('font-weight', '600');
});

test('Card_WhenFieldsHidden_ShouldHideKeyPointsAssigneeAndTags', async ({ mount, page }) => {
  const settings = {
    ...SETTINGS,
    cardFields: [
      {
        type: 'story' as const,
        showKey: false,
        showAssignee: false,
        showTags: false,
        showPoints: false,
        showEmptyFields: false,
        extraFields: [],
      },
    ],
  };
  await mount(
    <Card
      card={card({ key: 'SHIP-9', tags: [{ name: 'x', colour: null }] })}
      projectKey="SHIP"
      level="stories"
      compact={false}
      settings={settings}
      inDone={false}
    />,
    route,
  );
  await expect(page.getByTestId(ids.cardKey)).toHaveCount(0);
  await expect(page.getByTestId(ids.cardPoints)).toHaveCount(0);
  await expect(page.getByTestId(ids.cardAssignee)).toHaveCount(0);
  await expect(page.getByTestId(ids.cardTag)).toHaveCount(0);
});

test('Card_WhenExtraFields_ShouldListThemWithDashForEmpty', async ({ mount, page }) => {
  const withFields = card({
    key: 'SHIP-9',
    extraFields: [
      { fieldId: 'priority', label: 'Priority', text: '1' },
      { fieldId: 'severity', label: 'Severity', text: null },
    ],
  });
  await mount(
    <Card
      card={withFields}
      projectKey="SHIP"
      level="stories"
      compact={false}
      settings={SETTINGS}
      inDone={false}
    />,
    route,
  );
  const extras = page.getByTestId(ids.cardExtra);
  await expect(extras).toHaveCount(2);
  await expect(extras.nth(0)).toContainText('Priority');
  await expect(extras.nth(1)).toContainText('—');
});

test('Card_WhenTagsHidden_ShouldCloseUpAndKeepTheAssigneeOnTheParentLine', async ({
  mount,
  page,
}) => {
  const story = card({
    key: 'SHIP-46',
    assignee: TOM,
    parent: {
      id: 'f1',
      key: 'SHIP-103',
      type: { id: 'feature', name: 'Feature' },
      title: 'Mobile',
    },
    tags: [{ name: 'Payments', colour: 'info' }],
  });
  const hidden = {
    ...SETTINGS,
    cardFields: [{ ...SETTINGS.cardFields[0], showTags: false }],
  };
  const props = {
    card: story,
    projectKey: 'SHIP',
    level: 'stories',
    compact: false,
    inDone: false,
  } as const;
  const component = await mount(<Card {...props} settings={SETTINGS} />, route);
  const withTags = (await page.getByTestId(ids.card).boundingBox())!.height;

  await component.update(<Card {...props} settings={hidden} />);
  await expect(page.getByTestId(ids.cardTag)).toHaveCount(0);
  const withoutTags = (await page.getByTestId(ids.card).boundingBox())!.height;
  expect(withoutTags).toBeLessThan(withTags - 10);
  const parent = (await page.getByTestId(ids.cardParent).boundingBox())!;
  const assignee = (await page.getByTestId(ids.cardAssignee).boundingBox())!;
  expect(Math.abs(assignee.y + assignee.height / 2 - (parent.y + parent.height / 2))).toBeLessThan(
    2,
  );
});

test('Card_WhenNothingIsLeftBelowTheTitle_ShouldLeaveNoEmptyLine', async ({ mount, page }) => {
  const settings = {
    ...SETTINGS,
    cardFields: [{ ...SETTINGS.cardFields[0], showAssignee: false, showTags: false }],
  };
  await mount(
    <Card
      card={card({ key: 'SHIP-46', tags: [{ name: 'x', colour: null }] })}
      projectKey="SHIP"
      level="stories"
      compact={false}
      settings={settings}
      inDone={false}
    />,
    route,
  );
  // The key line and the title, and nothing else taking a grid row (and its gap).
  const rows = await page
    .getByTestId(ids.card)
    .evaluate(
      (element) =>
        [...element.children].filter((child) => getComputedStyle(child).display !== 'none').length,
    );
  expect(rows).toBe(2);
});

const peekCard = card({
  key: 'SHIP-158',
  title: 'Saved filters',
  parent: { id: 'f1', key: 'SHIP-103', type: { id: 'feature', name: 'Feature' }, title: 'Mobile' },
});

test('Card_WhenTitleClicked_ShouldOpenItemModal', async ({ mount, page }) => {
  await mount(
    <>
      <Card card={peekCard} level="stories" compact={false} settings={SETTINGS} inDone={false} />
      <LocationProbe />
    </>,
    route,
  );

  await page.getByTestId(ids.cardTitle).click();

  await expect(page.getByTestId(ids.locationProbe)).toHaveText(
    '/p/SHIP/boards/stories?item=SHIP-158',
  );
});

test('CardParent_WhenClicked_ShouldOpenParentInModal', async ({ mount, page }) => {
  await mount(
    <>
      <Card card={peekCard} level="stories" compact={false} settings={SETTINGS} inDone={false} />
      <LocationProbe />
    </>,
    route,
  );

  await page.getByTestId(ids.cardParent).getByTestId(itemPeekTestIds.link).click();

  await expect(page.getByTestId(ids.locationProbe)).toHaveText(
    '/p/SHIP/boards/stories?item=SHIP-103',
  );
});

test('Card_WhenLinkTitleIsOff_ShouldShowTheTitleAsPlainText', async ({ mount, page }) => {
  await mount(
    <Card
      card={peekCard}
      level="stories"
      compact={false}
      settings={SETTINGS}
      inDone={false}
      linkTitle={false}
    />,
    route,
  );

  await expect(page.getByTestId(ids.cardTitle)).toHaveText('Saved filters');
  await expect(page.getByTestId(ids.cardTitle).getByRole('link')).toHaveCount(0);
});

test('Card_WhenProjectKeyIsAnotherProject_ShouldKeepParentAsFullPageLink', async ({
  mount,
  page,
}) => {
  await mount(
    <>
      <Card
        card={peekCard}
        projectKey="KEY"
        level="stories"
        compact={false}
        settings={SETTINGS}
        inDone={false}
      />
      <LocationProbe />
    </>,
    route,
  );

  await expect(page.getByTestId(ids.cardParent).getByTestId(itemPeekTestIds.link)).toHaveAttribute(
    'href',
    '/p/KEY/items/SHIP-103',
  );
});

const STORY_PAPER = 'rgb(255, 255, 255)';
const BUG_PAPER = 'rgb(255, 224, 229)';
const LIGHT_ACCENT = 'rgb(37, 99, 201)';
const DARK_ACCENT = 'rgb(92, 200, 240)';

for (const theme of ['light', 'dark'] as const) {
  const label = theme === 'dark' ? 'Dark' : 'Light';
  const setTheme = (page: Parameters<Parameters<typeof test>[2]>[0]['page']) =>
    page.evaluate((value) => document.documentElement.setAttribute('data-theme', value), theme);

  test(`Card_When${label}_ShouldDrawStoryOnWhitePaperAndBugOnPinkPaper`, async ({
    mount,
    page,
  }) => {
    await mount(
      <div>
        <Card
          card={card({ key: 'SHIP-1' })}
          projectKey="SHIP"
          level="stories"
          compact={false}
          settings={withBugs}
          inDone={false}
        />
        <Card
          card={card({ key: 'SHIP-2', type: { id: 'bug', name: 'Bug' } })}
          projectKey="SHIP"
          level="stories"
          compact={false}
          settings={withBugs}
          inDone={false}
        />
      </div>,
      route,
    );
    await setTheme(page);

    await expect(page.locator('[data-key="SHIP-1"]')).toHaveCSS('background-color', STORY_PAPER);
    await expect(page.locator('[data-key="SHIP-2"]')).toHaveCSS('background-color', BUG_PAPER);
  });

  test(`Card_When${label}AndInDone_ShouldStillBePaperWithMutedTitle`, async ({ mount, page }) => {
    await mount(
      <Card
        card={card({ key: 'SHIP-3' })}
        projectKey="SHIP"
        level="stories"
        compact={false}
        settings={SETTINGS}
        inDone
      />,
      route,
    );
    await setTheme(page);

    await expect(page.getByTestId(ids.card)).toHaveCSS('background-color', STORY_PAPER);
    await expect(page.getByTestId(ids.cardTitle)).toHaveCSS('color', 'rgb(82, 98, 124)');
  });

  test(`Card_When${label}AndStyleRule_ShouldTintPaperAndRingAccentOnHover`, async ({
    mount,
    page,
  }) => {
    await mount(
      <Card
        card={card({ key: 'SHIP-9', styleRuleId: 'rule-blocked' })}
        projectKey="SHIP"
        level="stories"
        compact={false}
        settings={SETTINGS}
        inDone={false}
      />,
      route,
    );
    await setTheme(page);
    const element = page.getByTestId(ids.card);

    const background = await element.evaluate((el) => getComputedStyle(el).backgroundColor);
    expect(background).not.toBe(STORY_PAPER);
    expect(background).toMatch(/^(rgb|color)\(/);
    await expect(element).toHaveCSS('box-shadow', /3px 0px 0px 0px inset/);

    await element.hover();
    await expect(element).toHaveCSS(
      'border-top-color',
      theme === 'dark' ? DARK_ACCENT : LIGHT_ACCENT,
    );
    // The rule's left bar stays under the ring.
    await expect(element).toHaveCSS('box-shadow', /3px 0px 0px 0px inset/);
    await expect(element).toHaveCSS('background-color', background);
  });
}

test('Card_WhenActionItem_ShouldShowItsIconOnIndexPaper', async ({ mount, page }) => {
  await mount(
    <Card
      card={card({ key: 'SHIP-89', type: { id: 'action', name: 'Action item' } })}
      projectKey="SHIP"
      level="stories"
      compact={false}
      settings={SETTINGS}
      inDone={false}
    />,
    route,
  );

  await expect(page.getByTestId(componentTestIds.typeIcon)).toHaveAttribute('data-type', 'action');
  await expect(page.getByTestId(componentTestIds.typeIcon)).toHaveText('A');
  await expect(page.getByTestId(ids.card)).toHaveCSS('background-color', 'rgb(255, 255, 255)');
});

test('Card_WhenFeatureHasActionItems_ShouldCountThemInTheRollups', async ({ mount, page }) => {
  await mount(
    <Card
      card={card({
        ...feature,
        rollups: [
          {
            type: 'story',
            open: 1,
            closed: 1,
            inCurrentSprint: 0,
            inOtherSprint: 0,
            inProgress: 0,
          },
          {
            type: 'action',
            open: 1,
            closed: 2,
            inCurrentSprint: 0,
            inOtherSprint: 0,
            inProgress: 0,
          },
        ],
      })}
      projectKey="SHIP"
      level="features"
      compact={false}
      settings={withBugs}
      inDone={false}
    />,
    route,
  );
  await expect(page.getByTestId(ids.cardRollup)).toHaveText(['S1/2', 'A2/3']);
});

const mountCard = (
  item: CardDto,
  level: 'features' | 'stories',
  mount: Parameters<Parameters<typeof test>[2]>[0]['mount'],
) =>
  mount(
    <Card
      card={item}
      projectKey="SHIP"
      level={level}
      compact={false}
      settings={withBugs}
      inDone={false}
    />,
    route,
  );

test('Card_WhenFeatureAtRisk_ShouldShowHealthPill', async ({ mount, page }) => {
  await mountCard(card({ ...feature, health: 'atRisk' }), 'features', mount);
  await expect(page.getByTestId(ids.cardHealth)).toHaveText('At risk');
  await expect(page.getByTestId(ids.cardHealth)).toHaveAttribute('data-health', 'atRisk');
});

test('Card_WhenFeatureOnTrack_ShouldShowNoHealthPill', async ({ mount, page }) => {
  await mountCard(card({ ...feature, health: 'onTrack' }), 'features', mount);
  await expect(page.getByTestId(ids.cardTitle)).toBeVisible();
  await expect(page.getByTestId(ids.cardHealth)).toHaveCount(0);
});

test('Card_WhenStory_ShouldShowNoHealthPill', async ({ mount, page }) => {
  await mountCard(card({ key: 'SHIP-158', health: 'blocked' }), 'stories', mount);
  await expect(page.getByTestId(ids.cardTitle)).toBeVisible();
  await expect(page.getByTestId(ids.cardHealth)).toHaveCount(0);
});

for (const [name, tagsShown, setting, expected] of [
  ['TrueOverAnOffSetting', true, false, 1],
  ['FalseOverAnOnSetting', false, true, 0],
  ['NullFollowingAnOffSetting', null, false, 0],
  ['NullFollowingAnOnSetting', null, true, 1],
] as const) {
  test(`Card_WhenTagsShownIsSet_ShouldWinOverTheBoardSetting_${name}`, async ({ mount, page }) => {
    const settings = {
      ...SETTINGS,
      cardFields: SETTINGS.cardFields.map((field) => ({ ...field, showTags: setting })),
    };
    await mount(
      <Card
        card={card({ key: 'SHIP-158', tags: [{ name: 'Payments', colour: null }] })}
        projectKey={PROJECT.key}
        level="stories"
        compact={false}
        settings={settings}
        inDone={false}
        tagsShown={tagsShown}
      />,
      route,
    );
    await expect(page.getByTestId(ids.card)).toBeVisible();
    await expect(page.getByTestId(ids.cardTag)).toHaveCount(expected);
  });
}

for (const off of [true, false]) {
  test(`Card_WhenSprints${off ? 'Off_ShouldLeaveTheSprintOut' : 'On_ShouldShowTheSprint'}`, async ({
    mount,
    page,
  }) => {
    if (off) await stubSprintsOff(page);
    const withSprint = card({
      key: 'SHIP-9',
      extraFields: [
        { fieldId: 'priority', label: 'Priority', text: '1' },
        { fieldId: 'sprint', label: 'Sprint', text: 'Sprint 24' },
      ],
    });
    await mount(
      <Card
        card={withSprint}
        projectKey="SHIP"
        level="stories"
        compact={false}
        settings={SETTINGS}
        inDone={false}
      />,
      route,
    );
    await expect(page.getByTestId(ids.cardExtra)).toHaveCount(off ? 1 : 2);
  });
}
