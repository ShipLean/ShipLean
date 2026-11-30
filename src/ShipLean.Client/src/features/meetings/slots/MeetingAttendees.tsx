import type { FunctionComponent } from 'react';
import type { ProjectDto } from '@shiplean/core/api/projects';
import { meetingsTestIds } from '../testIds';

export interface MeetingAttendeesProps {
  project: ProjectDto;
  meetingKey: string;
}

// TODO: replaced by the c2a task with the real MeetingAttendees.
export const MeetingAttendees: FunctionComponent<MeetingAttendeesProps> = () => (
  <div data-testid={meetingsTestIds.slotMeetingAttendees} />
);
