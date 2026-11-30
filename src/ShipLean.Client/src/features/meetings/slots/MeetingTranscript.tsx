import type { FunctionComponent } from 'react';
import type { ProjectDto } from '@shiplean/core/api/projects';
import { meetingsTestIds } from '../testIds';

export interface MeetingTranscriptProps {
  project: ProjectDto;
  meetingKey: string;
}

// TODO: replaced by the c2a task with the real MeetingTranscript.
export const MeetingTranscript: FunctionComponent<MeetingTranscriptProps> = () => (
  <div data-testid={meetingsTestIds.slotMeetingTranscript} />
);
