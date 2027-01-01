import { expect, test } from 'vitest';
import { matchRoute } from '../../routes';
import { sameScreenIn } from './sameScreenIn';

test('sameScreenIn_WhenSprintRoute_ShouldFallBackToAllSprints', () => {
  for (const path of [
    '/p/SHIP/sprints/abc/backlog',
    '/p/SHIP/sprints/abc/taskboard',
    '/p/SHIP/sprints/abc/capacity',
    '/p/SHIP/sprints/abc/retro',
    '/p/SHIP/sprints/abc/demo',
  ]) {
    expect(sameScreenIn(matchRoute(path), 'PAY')).toBe('/p/PAY/sprints');
  }
});

test('sameScreenIn_WhenWorkItemRoute_ShouldFallBackToTheStoriesBacklog', () => {
  expect(sameScreenIn(matchRoute('/p/SHIP/items/SHIP-141'), 'PAY')).toBe('/p/PAY/backlogs/stories');
  expect(sameScreenIn(matchRoute('/p/SHIP/items/SHIP-101/attachments/a1'), 'PAY')).toBe(
    '/p/PAY/backlogs/stories',
  );
  expect(sameScreenIn(matchRoute('/p/SHIP/items/SHIP-101/board', '?settings=card'), 'PAY')).toBe(
    '/p/PAY/backlogs/stories',
  );
});

test('sameScreenIn_WhenDesignOverviewRoute_ShouldKeepTheTierAndDropTheItem', () => {
  expect(sameScreenIn(matchRoute('/p/SHIP/design', '?tier=DS3&item=SHIP-1'), 'PAY')).toBe(
    '/p/PAY/design?tier=DS3',
  );
  expect(sameScreenIn(matchRoute('/p/SHIP/design/tokens'), 'PAY')).toBe('/p/PAY/design/tokens');
});

test('sameScreenIn_WhenDesignMockupRoute_ShouldFallBackToTheMockupsList', () => {
  expect(sameScreenIn(matchRoute('/p/SHIP/design/mockups/SHIP-104'), 'PAY')).toBe(
    '/p/PAY/design/mockups',
  );
});

test('sameScreenIn_WhenMeetingRoute_ShouldFallBackToTheMeetingsList', () => {
  expect(sameScreenIn(matchRoute('/p/SHIP/meetings/SHIP-2400'), 'PAY')).toBe('/p/PAY/meetings');
});

test('sameScreenIn_WhenProjectScreen_ShouldKeepTheScreenAndItsQuery', () => {
  expect(sameScreenIn(matchRoute('/p/SHIP/backlogs/features', '?mode=tree'), 'PAY')).toBe(
    '/p/PAY/backlogs/features?mode=tree',
  );
  expect(sameScreenIn(matchRoute('/p/SHIP/settings/members'), 'PAY')).toBe(
    '/p/PAY/settings/members',
  );
  expect(sameScreenIn(matchRoute('/p/SHIP/boards/epics', '?settings=columns'), 'PAY')).toBe(
    '/p/PAY/boards/epics?settings=columns',
  );
});

test('sameScreenIn_WhenInstallLevelOrUnknown_ShouldOpenTheStoriesBacklog', () => {
  expect(sameScreenIn(matchRoute('/profile'), 'PAY')).toBe('/p/PAY/backlogs/stories');
  expect(sameScreenIn(undefined, 'PAY')).toBe('/p/PAY/backlogs/stories');
});

test('sameScreenIn_WhenAnItemIsOpenInAModal_ShouldDropTheItem', () => {
  expect(sameScreenIn(matchRoute('/p/SHIP/boards/stories', '?item=SHIP-12'), 'PAY')).toBe(
    '/p/PAY/boards/stories',
  );
});

test('sameScreenIn_WhenRetrosSearchHasFilters_ShouldOpenItUnfiltered', () => {
  expect(sameScreenIn(matchRoute('/p/SHIP/retros', '?q=flaky&sprint=s1&selected=r1'), 'PAY')).toBe(
    '/p/PAY/retros',
  );
  expect(sameScreenIn(matchRoute('/p/SHIP/retros/insights', '?view=impact&range=3'), 'PAY')).toBe(
    '/p/PAY/retros/insights?view=impact&range=3',
  );
});

test('sameScreenIn_WhenRetroItemRoute_ShouldFallBackToTheRetroFeatures', () => {
  expect(sameScreenIn(matchRoute('/p/SHIP/retros/items/SHIP-141', '?retro=r1'), 'PAY')).toBe(
    '/p/PAY/retros/features',
  );
  expect(sameScreenIn(matchRoute('/p/SHIP/retros/features'), 'PAY')).toBe('/p/PAY/retros/features');
});

test('sameScreenIn_WhenInspection_ShouldKeepViewRangeAndCutAndDropTheSprint', () => {
  expect(
    sameScreenIn(
      matchRoute('/p/SHIP/inspection', '?view=leadtime&range=all&cut=who&item=SHIP-1'),
      'PAY',
    ),
  ).toBe('/p/PAY/inspection?view=leadtime&range=all&cut=who');
  expect(
    sameScreenIn(
      matchRoute(
        '/p/SHIP/inspection',
        '?view=period&range=quarter&p=s-23&select=SHIP-194&tab=features',
      ),
      'PAY',
    ),
  ).toBe('/p/PAY/inspection?view=leadtime&range=quarter');
});

test('sameScreenIn_WhenRitualRoute_ShouldFallBackToTheRitualsList', () => {
  for (const path of ['/p/SHIP/rituals/r-1', '/p/SHIP/rituals/r-1/edit']) {
    expect(sameScreenIn(matchRoute(path, '?run=run-9'), 'PAY')).toBe('/p/PAY/rituals');
  }
  expect(sameScreenIn(matchRoute('/p/SHIP/rituals'), 'PAY')).toBe('/p/PAY/rituals');
  expect(sameScreenIn(matchRoute('/p/SHIP/rituals/new', '?starter=backlogTidy'), 'PAY')).toBe(
    '/p/PAY/rituals/new?starter=backlogTidy',
  );
});

test('sameScreenIn_WhenTaskBoardsAndTargetHasSprints_ShouldOpenItsSprints', () => {
  for (const path of ['/p/SHIP/task-boards', '/p/SHIP/task-boards/none']) {
    expect(sameScreenIn(matchRoute(path), 'PAY', true)).toBe('/p/PAY/sprints');
  }
});

test('sameScreenIn_WhenTaskBoardsAndTargetHasNoSprints_ShouldStayThere', () => {
  expect(sameScreenIn(matchRoute('/p/SHIP/task-boards'), 'PAY', false)).toBe('/p/PAY/task-boards');
  expect(sameScreenIn(matchRoute('/p/SHIP/task-boards/none'), 'PAY', false)).toBe(
    '/p/PAY/task-boards/none',
  );
});

test('sameScreenIn_WhenSprintRouteAndTargetHasNoSprints_ShouldOpenItsTaskBoards', () => {
  for (const path of [
    '/p/SHIP/sprints',
    '/p/SHIP/sprints/abc/backlog',
    '/p/SHIP/sprints/abc/taskboard',
    '/p/SHIP/sprints/abc/capacity',
    '/p/SHIP/sprints/abc/retro',
    '/p/SHIP/sprints/abc/demo',
  ]) {
    expect(sameScreenIn(matchRoute(path), 'PAY', false)).toBe('/p/PAY/task-boards');
  }
});

test('sameScreenIn_WhenOnFindings_ShouldDropTheInstallation', () => {
  const route = matchRoute('/p/SHIP/findings', '?installation=a.example');
  expect(route?.query.installation).toBe('a.example');
  expect(sameScreenIn(route, 'PAY')).toBe('/p/PAY/findings');
});
