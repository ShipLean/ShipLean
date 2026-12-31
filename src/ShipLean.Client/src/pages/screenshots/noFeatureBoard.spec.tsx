import { expect } from '@playwright/experimental-ct-react';
import { BOARD } from '../../features/noFeatureBoard/ct/fixtures';
import { stubNoFeatureBoard } from '../../features/noFeatureBoard/ct/stubNoFeatureBoard';
import { taskboardTestIds } from '../../features/taskboard/testIds';
import { pageShots } from './shoot';
import { stubShell, stubSprintsOff } from './shellStub';

// The No Feature board (mock-up sprintless-mode, 4): a loose bug and the loose tasks, from the contract's fixture.
// Regenerate with scripts/update-page-shots.sh noFeatureBoard.

pageShots([
  {
    name: 'no-feature-board',
    route: '/p/SHIP/task-boards/none',
    shell: true,
    arrange: async (page) => {
      await stubShell(page);
      await stubNoFeatureBoard(page, BOARD);
      await stubSprintsOff(page);
    },
    ready: (page) => expect(page.getByTestId(taskboardTestIds.card).first()).toBeVisible(),
  },
]);
