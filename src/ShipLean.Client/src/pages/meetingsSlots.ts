import type { ProjectDto } from '@shiplean/core/api/projects';
import type { MeetingsFiltersProps } from '../features/meetings/slots/MeetingsFilters';
import type { MeetingsListProps } from '../features/meetings/slots/MeetingsList';

// The Meetings list is two slots; each reads what it needs itself.
export function meetingsSlots(project: ProjectDto): {
  meetingsFilters: MeetingsFiltersProps;
  meetingsList: MeetingsListProps;
} {
  return { meetingsFilters: { project }, meetingsList: { project } };
}
