import type { SprintDto } from '@shiplean/core/api/sprints';

/** The Close sprint button shows on a running or ended sprint nobody has closed. A future sprint has nothing to close. */
export function canCloseSprint(sprint: Pick<SprintDto, 'status' | 'rolloverStatus'>): boolean {
  return sprint.status !== 'future' && sprint.rolloverStatus !== 'decided';
}
