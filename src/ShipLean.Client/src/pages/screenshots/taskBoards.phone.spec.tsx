import { expect } from '@playwright/experimental-ct-react';
import { taskBoardsTestIds as ids } from '../../features/taskBoards/testIds';
import { arrangeTaskBoards, TASK_BOARDS } from './fixtures/taskBoards';
import { phonePageShots } from './shootPhone';

// Task boards on a phone (mock-up sprintless-mode, 5). Regenerate with
// scripts/update-page-shots.sh src/pages/screenshots/taskBoards.phone.spec.tsx.

phonePageShots([
  {
    name: 'task-boards',
    route: '/p/SHIP/task-boards',
    shell: true,
    arrange: (page) => arrangeTaskBoards(page),
    ready: (page) => expect(page.getByTestId(ids.row)).toHaveCount(TASK_BOARDS.features.length),
  },
]);
