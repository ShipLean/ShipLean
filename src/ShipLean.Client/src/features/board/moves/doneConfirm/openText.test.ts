import { expect, test } from 'vitest';
import { boardOfChildren, openText } from './openText';

const rollups = [
  {
    type: 'feature' as const,
    open: 1,
    closed: 0,
    inCurrentSprint: 0,
    inOtherSprint: 0,
    inProgress: 0,
  },
  {
    type: 'story' as const,
    open: 2,
    closed: 1,
    inCurrentSprint: 0,
    inOtherSprint: 0,
    inProgress: 0,
  },
  { type: 'bug' as const, open: 1, closed: 3, inCurrentSprint: 0, inOtherSprint: 0, inProgress: 0 },
];

test('openText_WhenSeveralTypesAreOpenOnFeatures_ShouldCountEachByType', () => {
  expect(openText(rollups, 'features')).toBe('2 stories, 1 bug and 1 nested Feature');
});

test('openText_WhenSeveralTypesAreOpenOnEpics_ShouldListFeaturesFirst', () => {
  expect(openText(rollups, 'epics')).toBe('1 Feature, 2 stories and 1 bug');
});

test('openText_WhenOneTypeHasOneOpen_ShouldUseTheSingular', () => {
  expect(
    openText(
      [{ type: 'story', open: 1, closed: 0, inCurrentSprint: 0, inOtherSprint: 0, inProgress: 0 }],
      'features',
    ),
  ).toBe('1 story');
});

test('openText_WhenNothingIsOpen_ShouldBeEmpty', () => {
  expect(
    openText(
      [{ type: 'story', open: 0, closed: 4, inCurrentSprint: 0, inOtherSprint: 0, inProgress: 0 }],
      'features',
    ),
  ).toBe('');
});

test('boardOfChildren_WhenEpics_ShouldBeTheFeaturesBoard', () => {
  expect(boardOfChildren('epics')).toBe('Features');
  expect(boardOfChildren('features')).toBe('Stories');
});

test('openText_WhenActionItemsAreOpen_ShouldCountThemAfterBugs', () => {
  const withAction = [
    ...rollups,
    {
      type: 'action' as const,
      open: 2,
      closed: 0,
      inCurrentSprint: 0,
      inOtherSprint: 0,
      inProgress: 0,
    },
  ];
  expect(openText(withAction, 'features')).toBe(
    '2 stories, 1 bug, 2 action items and 1 nested Feature',
  );
  expect(openText(withAction, 'epics')).toBe('1 Feature, 2 stories, 1 bug and 2 action items');
});
