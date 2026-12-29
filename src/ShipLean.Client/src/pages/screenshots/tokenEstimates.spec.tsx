import { expect } from '@playwright/experimental-ct-react';
import { componentTestIds } from '../../components/testIds';
import { estimateTestIds } from '../../components/estimate/testIds';
import { backlogTestIds } from '../../features/backlog/testIds';
import { planningSprints } from '../../features/backlog/ct/fixtures';
import { stubBacklog } from '../../features/backlog/ct/stubApi';
import { tokenPlanningView } from '../../features/backlog/planning/tokenPlanningView';
import { boardTestIds } from '../../features/board/testIds';
import { stubBoard } from '../../features/board/ct/stubApi';
import { featureTestIds } from '../../features/feature/testIds';
import { settingsTestIds } from '../../features/settings/testIds';
import { sprintsTestIds } from '../../features/sprints/testIds';
import { workItemTestIds } from '../../features/workItem/testIds';
import { BOARD_ID } from './fixtures/boards';
import { stubFeaturePage } from './fixtures/feature';
import {
  FEATURE_BOARD_PARENT_ROUTE,
  arrangeFeatureBoard,
  featureBoardReady,
} from './fixtures/featureBoardStubs';
import {
  SPRINT_BACKLOG_ROUTE,
  expectMarks,
  inTokens,
  storyReady,
  stubTokenEstimatesPanel,
  stubTokenSprintBacklog,
  stubTokenStory,
  stubTokenTree,
  tokenFeature,
  tokenFeatureBoard,
  tokenFeaturesBoard,
  tokenTreeRows,
} from './fixtures/tokenEstimates';
import { stubShell } from './shellStub';
import { pageShots } from './shoot';

// The pages of a project that estimates in tokens (SHIP-177).

pageShots([
  {
    name: 'token-stories-tree',
    route: '/p/SHIP/backlogs/stories?mode=tree',
    shell: true,
    arrange: stubTokenTree,
    ready: async (page) => {
      await expect(page.getByTestId(backlogTestIds.row)).toHaveCount(
        tokenTreeRows.filter((row) => row.kind === 'item').length,
      );
      await expectMarks(page, ['600kΣ750k', 'Σ590k+1?', '850', '120k', '?']);
    },
  },
  {
    name: 'token-features-board',
    route: '/p/SHIP/boards/features',
    shell: true,
    arrange: async (page) => {
      await stubShell(page);
      await stubBoard(page, tokenFeaturesBoard(), {
        level: 'features',
        preferences: { [`view:board-lanes:${BOARD_ID}`]: 'on' },
      });
      await inTokens(page);
    },
    ready: async (page) => {
      await expect(page.getByTestId(boardTestIds.card).first()).toBeVisible();
      await expectMarks(page, ['600kΣ750k', 'Σ590k+1?', '850', '?']);
    },
  },
  {
    name: 'token-feature',
    route: '/p/SHIP/items/SHIP-100',
    shell: true,
    arrange: async (page) => {
      await stubFeaturePage(page, tokenFeature);
      await page.route('**/api/work-items/*/retros', (route) =>
        route.fulfill({ json: { cards: [], rows: [] } }),
      );
      await inTokens(page);
    },
    ready: async (page) => {
      await expect(page.getByTestId(featureTestIds.statusBand)).toBeVisible();
      await expect(page.getByTestId(featureTestIds.linkCard).first()).toBeVisible();
      await expect(page.getByTestId(featureTestIds.railItem)).toHaveCount(4);
      await expect(page.getByTestId(featureTestIds.logCount)).toHaveText('3');
      await expect(page.getByTestId(workItemTestIds.description).locator('img')).toHaveJSProperty(
        'complete',
        true,
      );
      await expect(page.getByTestId(workItemTestIds.history)).toBeVisible();
      await expect(page.getByTestId(estimateTestIds.fieldInput)).toHaveValue('600k');
      await expectMarks(page, ['Σ590k+1?', '850', '160k', '?']);
    },
    // Taller than the other pages, so the stories are in the picture with the Feature's own estimate.
    act: (page) => page.setViewportSize({ width: 1440, height: 1600 }),
  },
  {
    name: 'token-story',
    route: '/p/SHIP/items/SHIP-141',
    shell: true,
    arrange: stubTokenStory,
    ready: storyReady,
  },
  {
    name: 'token-feature-board',
    route: FEATURE_BOARD_PARENT_ROUTE,
    shell: true,
    arrange: async (page) => {
      await arrangeFeatureBoard(page, tokenFeatureBoard);
      await inTokens(page);
    },
    ready: async (page) => {
      await featureBoardReady(page);
      await expectMarks(page, ['120k', '?']);
    },
  },
  {
    name: 'token-sprint-backlog',
    route: SPRINT_BACKLOG_ROUTE,
    shell: true,
    arrange: stubTokenSprintBacklog,
    ready: async (page) => {
      await expect(page.getByTestId(sprintsTestIds.storyRow)).toHaveCount(5);
      await expect(page.getByTestId(sprintsTestIds.kpiRemaining)).toContainText('1.19m');
      await expectMarks(page, ['600kΣ750k', 'Σ590k+1?', '850', '120k', '?']);
    },
  },
  {
    name: 'token-planning',
    route: '/p/SHIP/backlogs/stories?mode=planning',
    shell: true,
    arrange: async (page) => {
      await stubShell(page);
      await stubBacklog(page, tokenPlanningView(), {
        sprints: planningSprints(),
      });
      await inTokens(page);
    },
    ready: async (page) => {
      // The running sprint starts closed: Sprint 25's row and the three of the Backlog.
      await expect(page.getByTestId(backlogTestIds.row)).toHaveCount(4);
      await expectMarks(page, ['185k', '?']);
    },
  },
  // The panel with Tokens picked and not yet saved, then what Save asks. The dialog covers the panel, so two shots.
  {
    name: 'token-estimates-panel',
    route: '/p/SHIP/settings/sprints',
    shell: true,
    arrange: stubTokenEstimatesPanel,
    ready: (page) => expect(page.getByTestId(settingsTestIds.estimatesPanel)).toBeVisible(),
    act: async (page) => {
      await page.getByTestId(settingsTestIds.estimateTokens).check();
      await expect(page.getByTestId(settingsTestIds.velocityHidden)).toBeVisible();
    },
  },
  {
    name: 'token-estimates-dialog',
    route: '/p/SHIP/settings/sprints',
    shell: true,
    arrange: stubTokenEstimatesPanel,
    ready: (page) => expect(page.getByTestId(settingsTestIds.estimatesPanel)).toBeVisible(),
    act: async (page) => {
      await page.getByTestId(settingsTestIds.estimateTokens).check();
      await page.getByTestId(settingsTestIds.save).click();
      await expect(page.getByTestId(componentTestIds.dialog)).toBeVisible();
      await expect(page.getByTestId(settingsTestIds.unitDialogPointed)).toBeVisible();
    },
  },
]);
