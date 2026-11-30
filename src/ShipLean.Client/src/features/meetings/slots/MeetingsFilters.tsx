import type { FunctionComponent } from 'react';
import type { ProjectDto } from '@shiplean/core/api/projects';
import { meetingsTestIds } from '../testIds';

export interface MeetingsFiltersProps {
  project: ProjectDto;
}

// TODO: replaced by the c1 task with the real MeetingsFilters.
export const MeetingsFilters: FunctionComponent<MeetingsFiltersProps> = () => (
  <div data-testid={meetingsTestIds.slotMeetingsFilters} />
);
