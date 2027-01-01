import { expect } from '@playwright/experimental-ct-react';
import { shellTestIds } from '../../features/shell/testIds';
import { FEATURE_BOARD_PARENT_VIEW, FEATURE_BOARD_VIEW } from './fixtures/featureBoardView';
import {
  FEATURE_BOARD_PARENT_ROUTE,
  FEATURE_BOARD_PEOPLE,
  FEATURE_BOARD_ROUTE,
  arrangeFeatureBoard,
  featureBoardReady,
} from './fixtures/featureBoardStubs';
import { pageShots } from './shoot';
import { stubSprintsOff } from './shellStub';

pageShots([
  {
    name: 'feature-board',
    route: FEATURE_BOARD_ROUTE,
    shell: true,
    arrange: (p) => arrangeFeatureBoard(p, FEATURE_BOARD_VIEW),
    ready: featureBoardReady,
  },
  {
    name: 'feature-board-parent',
    route: FEATURE_BOARD_PARENT_ROUTE,
    shell: true,
    arrange: (p) => arrangeFeatureBoard(p, FEATURE_BOARD_PARENT_VIEW),
    ready: featureBoardReady,
  },
  {
    name: 'feature-board-people',
    route: FEATURE_BOARD_PARENT_ROUTE,
    shell: true,
    arrange: (p) => arrangeFeatureBoard(p, FEATURE_BOARD_PARENT_VIEW, FEATURE_BOARD_PEOPLE),
    ready: featureBoardReady,
  },
]);

// Sprints off (SHIP-810): the crumbs go through Task boards, and the sprint pills and list are gone.
pageShots([
  {
    name: 'feature-board-sprintless',
    route: FEATURE_BOARD_ROUTE,
    shell: true,
    arrange: async (p) => {
      await arrangeFeatureBoard(p, FEATURE_BOARD_VIEW);
      await stubSprintsOff(p);
    },
    ready: async (p) => {
      await featureBoardReady(p);
      await expect(p.getByTestId(shellTestIds.crumbs)).toContainText('Task boards');
    },
  },
]);
