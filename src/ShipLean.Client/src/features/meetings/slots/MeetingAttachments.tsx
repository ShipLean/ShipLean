import type { FunctionComponent } from 'react';
import type { ProjectDto } from '@shiplean/core/api/projects';
import { meetingsTestIds } from '../testIds';

export interface MeetingAttachmentsProps {
  project: ProjectDto;
  meetingKey: string;
}

// TODO: replaced by the c2b task with the real MeetingAttachments.
export const MeetingAttachments: FunctionComponent<MeetingAttachmentsProps> = () => (
  <div data-testid={meetingsTestIds.slotMeetingAttachments} />
);
