import type { test } from '@playwright/experimental-ct-react';
import type { TaskBoardFeatureDto, TaskBoardsDto } from '@shiplean/core/api/views';

type Page = Parameters<Parameters<typeof test>[2]>[0]['page'];

const active = {
  id: '00000003-0000-4000-8001-000000000202',
  name: 'Active',
  category: 'inProgress',
} as const;

export function featureRow(over: Partial<TaskBoardFeatureDto> = {}): TaskBoardFeatureDto {
  return {
    key: 'SHIP-101',
    title: 'Checkout v2',
    state: active,
    featuresUnder: 0,
    storiesClosed: 4,
    storiesInProgress: 2,
    storiesTotal: 8,
    pointsDone: 13,
    pointsInProgress: 5,
    pointsTotal: 26,
    tokens: null,
    ...over,
  };
}

export const boards: TaskBoardsDto = {
  features: [
    featureRow(),
    featureRow({
      key: 'SHIP-103',
      title: 'Reporting with a long title that has to wrap on a narrow phone screen',
      featuresUnder: 1,
      storiesClosed: 1,
      storiesInProgress: 1,
      storiesTotal: 4,
      pointsDone: null,
      pointsInProgress: null,
      pointsTotal: null,
    }),
  ],
  noFeature: {
    storiesClosed: 0,
    storiesInProgress: 0,
    storiesTotal: 1,
    pointsDone: 0,
    pointsInProgress: 0,
    pointsTotal: 2,
    looseTasks: 2,
    tokens: null,
  },
};

/** Answers the Task boards read of project p1 and collects what is reported about opened boards. */
export async function stubTaskBoards(page: Page, data: TaskBoardsDto) {
  const opened: unknown[] = [];
  await page.route('**/api/projects/p1/task-boards', (r) => r.fulfill({ json: data }));
  await page.route('**/api/projects/p1/usage/board-opened-from-item', (r) => {
    opened.push(r.request().postDataJSON());
    return r.fulfill({ status: 204 });
  });
  return opened;
}
