import type { FunctionComponent } from 'react';
import type { ProjectDto } from '@shiplean/core/api/projects';
import { meetingsTestIds } from '../testIds';

export interface MeetingHeaderProps {
  project: ProjectDto;
  meetingKey: string;
}

// TODO: replaced by the c2a task with the real MeetingHeader.
export const MeetingHeader: FunctionComponent<MeetingHeaderProps> = () => (
  <div data-testid={meetingsTestIds.slotMeetingHeader} />
);
