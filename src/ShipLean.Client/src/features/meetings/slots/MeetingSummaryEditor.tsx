import type { FunctionComponent } from 'react';
import type { ProjectDto } from '@shiplean/core/api/projects';
import { meetingsTestIds } from '../testIds';

export interface MeetingSummaryEditorProps {
  project: ProjectDto;
  meetingKey: string;
}

// TODO: replaced by the c3 task with the real MeetingSummaryEditor.
export const MeetingSummaryEditor: FunctionComponent<MeetingSummaryEditorProps> = () => (
  <div data-testid={meetingsTestIds.slotMeetingSummaryEditor} />
);
