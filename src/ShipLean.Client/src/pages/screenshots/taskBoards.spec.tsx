import { expect } from '@playwright/experimental-ct-react';
import { taskBoardsTestIds as ids } from '../../features/taskBoards/testIds';
import { arrangeTaskBoards, TASK_BOARDS } from './fixtures/taskBoards';
import { pageShots } from './shoot';

// Task boards, the screen a project with sprints off has where Sprints was (mock-up sprintless-mode, 3), with the rows
// and with no Feature yet. Regenerate with scripts/update-page-shots.sh taskBoards.

pageShots([
  {
    name: 'task-boards',
    route: '/p/SHIP/task-boards',
    shell: true,
    arrange: (page) => arrangeTaskBoards(page),
    ready: (page) => expect(page.getByTestId(ids.row)).toHaveCount(TASK_BOARDS.features.length),
  },
  {
    name: 'task-boards-empty',
    route: '/p/SHIP/task-boards',
    shell: true,
    arrange: (page) => arrangeTaskBoards(page, { ...TASK_BOARDS, features: [] }),
    ready: (page) => expect(page.getByTestId(ids.empty)).toBeVisible(),
  },
]);
