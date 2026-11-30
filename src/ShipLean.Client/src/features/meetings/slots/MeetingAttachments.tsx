import type { FunctionComponent } from 'react';
import type { ProjectDto } from '@shiplean/core/api/projects';
import { AttachmentsSection } from '../../workItem/side/AttachmentsSection';
import { meetingsTestIds } from '../testIds';

export interface MeetingAttachmentsProps {
  project: ProjectDto;
  meetingKey: string;
}

// The meeting's files: the work item Attachments section bound to the meeting's key. It saves at once and reads nothing
// from a form, so it needs no wrapper beyond the slot.
export const MeetingAttachments: FunctionComponent<MeetingAttachmentsProps> = ({
  project,
  meetingKey,
}) => (
  <div data-testid={meetingsTestIds.slotMeetingAttachments}>
    <AttachmentsSection project={project} itemKey={meetingKey} />
  </div>
);
