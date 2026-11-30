import type { FunctionComponent } from 'react';
import type { ProjectDto } from '@shiplean/core/api/projects';
import { meetingsTestIds } from '../testIds';

export interface MeetingLinksPanelProps {
  project: ProjectDto;
  meetingKey: string;
}

// TODO: replaced by the c2b task with the real MeetingLinksPanel.
export const MeetingLinksPanel: FunctionComponent<MeetingLinksPanelProps> = () => (
  <div data-testid={meetingsTestIds.slotMeetingLinksPanel} />
);
