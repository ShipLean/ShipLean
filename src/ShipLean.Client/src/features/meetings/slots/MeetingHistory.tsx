import type { FunctionComponent } from 'react';
import type { ProjectDto } from '@shiplean/core/api/projects';
import { HistorySection } from '../../workItem/side/HistorySection';
import { meetingsTestIds } from '../testIds';

export interface MeetingHistoryProps {
  project: ProjectDto;
  meetingKey: string;
}

const HINT =
  'Who changed the meeting and when, newest first. An edited transcript or summary shows only that it was edited: the old text is not kept anywhere.';

// The meeting's history: the work item History section on the meeting's key, with a hint that says what a meeting records.
export const MeetingHistory: FunctionComponent<MeetingHistoryProps> = ({ project, meetingKey }) => (
  <div data-testid={meetingsTestIds.slotMeetingHistory}>
    <HistorySection project={project} itemKey={meetingKey} hint={HINT} />
  </div>
);
