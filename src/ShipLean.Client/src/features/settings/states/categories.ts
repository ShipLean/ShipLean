import {
  STATE_CATEGORIES,
  WORK_ITEM_TYPE_IDS,
  type StateCategory,
  type WorkItemTypeId,
} from '@shiplean/core/api/refs';

export const CATEGORY_LABELS: Record<StateCategory, string> = {
  proposed: 'Proposed',
  inProgress: 'In progress',
  resolved: 'Resolved',
  completed: 'Completed',
  removed: 'Removed',
};

export const CATEGORIES = STATE_CATEGORIES;

export const parseCategory = (value: string): StateCategory =>
  STATE_CATEGORIES.find((c) => c === value) ?? 'proposed';

/** A meeting has one fixed state that nobody edits, so the States tab and its checks leave the type out. */
export type StateTabType = Exclude<WorkItemTypeId, 'meeting'>;

export const STATE_TAB_TYPES: readonly StateTabType[] = WORK_ITEM_TYPE_IDS.filter(
  (type): type is StateTabType => type !== 'meeting',
);

export const TYPE_LABELS: Record<WorkItemTypeId, string> = {
  epic: 'Epic',
  feature: 'Feature',
  story: 'User Story',
  bug: 'Bug',
  task: 'Task',
  action: 'Action item',
  bau: 'BAU',
  meeting: 'Meeting',
};
