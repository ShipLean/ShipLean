import { expect } from '@playwright/experimental-ct-react';
import { backlogTestIds } from '../../features/backlog/testIds';
import { sprintsTestIds } from '../../features/sprints/testIds';
import {
  SPRINT_BACKLOG_ROUTE,
  expectMarks,
  storyReady,
  stubTokenSprintBacklog,
  stubTokenStory,
  stubTokenTree,
  tokenTreeRows,
} from './fixtures/tokenEstimates';
import { phonePageShots } from './shootPhone';

// The phone pages of a project that estimates in tokens (SHIP-177): the twin of tokenEstimates.spec.tsx.

phonePageShots([
  {
    name: 'token-stories-list',
    route: '/p/SHIP/backlogs/stories?mode=tree',
    shell: true,
    arrange: stubTokenTree,
    ready: async (page) => {
      await expect(page.getByTestId(backlogTestIds.row)).toHaveCount(
        tokenTreeRows.filter((row) => row.kind === 'item').length,
      );
      await expectMarks(page, ['600kΣ750k', '850']);
    },
  },
  {
    name: 'token-story',
    route: '/p/SHIP/items/SHIP-141',
    shell: true,
    arrange: stubTokenStory,
    fullPage: true,
    ready: storyReady,
  },
  {
    name: 'token-sprint-backlog',
    route: SPRINT_BACKLOG_ROUTE,
    shell: true,
    arrange: stubTokenSprintBacklog,
    fullPage: true,
    ready: async (page) => {
      await expect(page.getByTestId(sprintsTestIds.storyRow)).toHaveCount(5);
      await expectMarks(page, ['600kΣ750k', 'Σ590k+1?', '?']);
    },
  },
]);
