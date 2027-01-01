import type { NoFeatureSummaryDto, TaskBoardFeatureDto } from '@shiplean/core/api/views';

/** The numbers a Feature's row and the No Feature row share. */
export type RowNumbers = TaskBoardFeatureDto | NoFeatureSummaryDto;

/** What a row's bar counts: its points when they add up to more than 0, else its stories and bugs (a token project has no points). */
export function barOf(row: RowNumbers) {
  return !row.pointsTotal
    ? {
        done: row.storiesClosed,
        inProgress: row.storiesInProgress,
        total: row.storiesTotal,
        unit: 'stories and bugs',
      }
    : {
        done: row.pointsDone ?? 0,
        inProgress: row.pointsInProgress ?? 0,
        total: row.pointsTotal,
        unit: 'points',
      };
}

export const looseTasksText = (count: number) => `${count} loose ${count === 1 ? 'task' : 'tasks'}`;

export const featuresUnderText = (count: number) =>
  `${count} ${count === 1 ? 'Feature' : 'Features'} under it`;
