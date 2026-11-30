import type { FunctionComponent } from 'react';
import type { ProjectDto } from '@shiplean/core/api/projects';
import { DiscussionSection } from '../../workItem/discussion/DiscussionSection';
import { meetingsLinksTestIds } from '../linksTestIds';

export interface MeetingDiscussionProps {
  project: ProjectDto;
  meetingKey: string;
}

// The comments on the meeting's key: the work item Discussion section, so agents can log what they did with the meeting.
export const MeetingDiscussion: FunctionComponent<MeetingDiscussionProps> = ({
  project,
  meetingKey,
}) => (
  <div data-testid={meetingsLinksTestIds.slotMeetingDiscussion}>
    <DiscussionSection
      project={project}
      itemKey={meetingKey}
      subtitle="Agents note here what they did with the meeting"
    />
  </div>
);
