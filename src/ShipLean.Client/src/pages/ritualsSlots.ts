import type { ProjectDto } from '@shiplean/core/api/projects';
import type { RitualStarterId } from '../features/rituals/ritualQueries';

// What each Rituals page hands its component: the project, and for one ritual or its form the ritual and the starter.
export function ritualsSlots(project: ProjectDto): { ritualsList: { project: ProjectDto } } {
  return { ritualsList: { project } };
}

export function ritualFormSlots(
  project: ProjectDto,
  ritualId: string | undefined,
  starter: RitualStarterId | undefined,
): {
  ritualForm: {
    project: ProjectDto;
    ritualId: string | undefined;
    starter: RitualStarterId | undefined;
  };
} {
  return { ritualForm: { project, ritualId, starter } };
}
