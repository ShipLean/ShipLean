import type { TaskBoardFeatureDto, TaskBoardsDto } from '@shiplean/core/api/views';
import { boards, featureRow, stubTaskBoards } from '../../../features/taskBoards/ct/fixtures';
import type { Page } from '../shoot';
import { stubShell, stubSprintsOff } from '../shellStub';

// What the Task boards page shots (desktop and phone) share. The numbers are the mock-up's (sprintless-mode, 3).
const feature = (
  key: string,
  title: string,
  [storiesClosed, storiesInProgress, storiesTotal]: [number, number, number],
  [pointsDone, pointsInProgress, pointsTotal]: [number, number, number],
  over: Partial<TaskBoardFeatureDto> = {},
) =>
  featureRow({
    key,
    title,
    storiesClosed,
    storiesInProgress,
    storiesTotal,
    pointsDone,
    pointsInProgress,
    pointsTotal,
    ...over,
  });

export const TASK_BOARDS: TaskBoardsDto = {
  features: [
    feature('SHIP-101', 'Checkout v2', [4, 2, 8], [13, 7, 26]),
    feature('SHIP-102', 'Mobile sign-in', [1, 2, 4], [3, 8, 19]),
    feature('SHIP-103', 'Reporting', [1, 0, 5], [2, 0, 28], { featuresUnder: 1 }),
    feature('SHIP-104', 'Ops hygiene', [1, 0, 3], [3, 0, 11], {
      state: { id: 's-new', name: 'New', category: 'proposed' },
    }),
  ],
  noFeature: boards.noFeature,
};

export async function arrangeTaskBoards(page: Page, data: TaskBoardsDto = TASK_BOARDS) {
  await stubShell(page);
  await stubSprintsOff(page);
  await stubTaskBoards(page, data);
}
