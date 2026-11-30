import type { FunctionComponent } from 'react';
import type { ProjectDto } from '@shiplean/core/api/projects';
import { meetingsTestIds } from '../testIds';

export interface MeetingsListProps {
  project: ProjectDto;
}

// TODO: replaced by the c1 task with the real MeetingsList.
export const MeetingsList: FunctionComponent<MeetingsListProps> = () => (
  <div data-testid={meetingsTestIds.slotMeetingsList} />
);
